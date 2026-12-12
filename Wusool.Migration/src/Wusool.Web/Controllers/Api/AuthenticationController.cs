using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Authentication;
using Microsoft.EntityFrameworkCore;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Web.Controllers.Api;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthenticationController(IConfiguration configuration) : ApiControllerBase
{
    // Deferred resolution lets missing SQL configuration return a safe 503;
    // there is no alternate production store or local authentication fallback.
    private UserManager<IdentityUser> Users => HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
    private SignInManager<IdentityUser> SignIns => HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>();
    private ServerAccountContext Accounts => HttpContext.RequestServices.GetRequiredService<ServerAccountContext>();
    private bool Configured => !string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool"));

    [AllowAnonymous]
    [HttpPost("/api/auth/login")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("authentication")]
    public async Task<IActionResult> Login(LoginRequest input)
    {
        if (!Configured) return Failure(503, "AUTHENTICATION_UNAVAILABLE", "Authentication storage is not configured.");
        var user = await Users.FindByEmailAsync(input.Email.Trim());
        if (user is null){await Telemetry("login-rejected",null);return InvalidCredentials();}
        var result = await SignIns.CheckPasswordSignInAsync(user, input.Password, lockoutOnFailure: true);
        // Do not disclose whether an email exists, is locked out or is not allowed.
        if (!result.Succeeded){await Telemetry("login-rejected",user.Id);return InvalidCredentials();}
        if(!user.EmailConfirmed&&await HttpContext.RequestServices.GetRequiredService<WusoolDbContext>().Set<Wusool.Domain.Profiles.UserRegistration>().AsNoTracking().AnyAsync(r=>r.UserId==user.Id&&r.ConfirmedAt==null,HttpContext.RequestAborted)){
            await Telemetry("login-email-unconfirmed",user.Id);
            return Failure(403,"EMAIL_VERIFICATION_REQUIRED","Confirm your email before signing in. Enter your existing password and select Resend email confirmation for a fresh link.");
        }
        var assignedRoles=await Users.GetRolesAsync(user);
        if(!ServerAccountContext.IdentityAllowsPortal(assignedRoles.ToArray(),input.Role)){
            await Telemetry("login-portal-rejected",user.Id);return InvalidCredentials();
        }
        // Prevent an active organization representative from entering the ordinary
        // User portal, including legacy representatives whose Identity role is "User".
        // The Organization portal continues to validate its live SQL membership.
        if(input.Role=="User" && assignedRoles.Count==1 && assignedRoles[0]=="User")
        {
            var organization=await HttpContext.RequestServices.GetRequiredService<Wusool.Application.Catalog.IOrganizationAccess>()
                .ContextAsync(user.Id,HttpContext.RequestAborted);
            if(organization is not null && organization.OrganizationStatus=="active" && organization.ApprovalStatus=="approved")
            {
                await Telemetry("login-portal-rejected",user.Id);
                return InvalidCredentials();
            }
        }
        var requireSignInCode = EmailOtpPolicy.RequireAtSignIn(configuration);
        var emailMode = requireSignInCode && EmailOtpPolicy.Enabled(configuration);
        var mfaEnabled = emailMode || (requireSignInCode && Users.SupportsUserTwoFactor && await Users.GetTwoFactorEnabledAsync(user));
        if(emailMode){
            try{
                var otp=HttpContext.RequestServices.GetRequiredService<EmailOtp>();
                if(string.IsNullOrEmpty(input.EmailCode)){
                    // "Resend" keeps the same sign-in attempt and the same code; only a missing/expired attempt gets a new one.
                    var resent=input.ResendCode?await otp.Resend(user,"login","",input.EmailChallengeId,HttpContext.RequestAborted):null;
                    var challenge=resent??await otp.Issue(user,"login","",HttpContext.RequestAborted);
                    var problem=new ProblemDetails{Status=403,Title="Enter the verification code sent to your account email."};problem.Extensions["code"]="EMAIL_CODE_REQUIRED";problem.Extensions["challengeId"]=challenge;
                    problem.Extensions["resent"]=resent is not null;problem.Extensions["sentTo"]=EmailOtp.MaskEmail(user.Email);
                    problem.Extensions["expiresIn"]=EmailOtp.LifetimeSeconds;problem.Extensions["resendAfter"]=EmailOtp.ResendSeconds;
                    return StatusCode(403,problem);
                }
                if(!await otp.Verify(user,"login","",input.EmailChallengeId,input.EmailCode,HttpContext.RequestAborted))return Failure(401,"EMAIL_CODE_INVALID","The email code is invalid, expired or already used.");
            }catch(Wusool.Application.Catalog.ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}
        }
        else if (mfaEnabled)
        {
            if (string.IsNullOrEmpty(input.AuthenticatorCode))
                return Failure(403, "MFA_REQUIRED", "Enter the six-digit code from your enrolled authenticator.");
            if (!await Users.VerifyTwoFactorTokenAsync(user, Users.Options.Tokens.AuthenticatorTokenProvider, input.AuthenticatorCode))
            {
                if (Users.SupportsUserLockout) await Users.AccessFailedAsync(user);
                await Telemetry("login-mfa-rejected",user.Id); return InvalidCredentials();
            }
            if (Users.SupportsUserLockout) await Users.ResetAccessFailedCountAsync(user);
        }
        var established = await Accounts.ReadAsync(user);
        var account = await Accounts.ReadAsync(user,input.Role);
        var onboarding=false;
        if(account is null&&input.Role=="Organization"&&established?.Role=="User"&&user.EmailConfirmed){
            var db=HttpContext.RequestServices.GetRequiredService<WusoolDbContext>();
            onboarding=await db.Set<Wusool.Domain.Profiles.OrganizationRegistrationRequest>().AsNoTracking().AnyAsync(r=>r.UserId==user.Id&&(r.State=="pending"||r.State=="rejected")&&r.OrganizationId==null,HttpContext.RequestAborted);
            if(onboarding)account=established;
        }
        if (account is null)
        {
            await Telemetry("login-context-rejected",user.Id);
            if(established is not null)return InvalidCredentials();
            return Failure(403, "AUTHENTICATION_INCOMPLETE", "This account requires a server account context that is not configured.");
        }
        // Submitted role is only a portal selector, never an assigned privilege.
        if (!onboarding&&!string.Equals(input.Role, account.Role, StringComparison.Ordinal)){await Telemetry("login-context-rejected",user.Id);return InvalidCredentials();}
        try
        {
            await SignIns.SignInWithClaimsAsync(user, isPersistent: false,
                emailMode ? [new System.Security.Claims.Claim("amr","mfa"),new System.Security.Claims.Claim("amr","email_otp")] : mfaEnabled ? [new System.Security.Claims.Claim("amr","mfa")] : []);
        }
        catch (ServerAccountContextRejectedException)
        {
            await Telemetry("login-context-rejected",user.Id);
            return Failure(403, "AUTHENTICATION_INCOMPLETE", "This account requires a server account context that is not configured.");
        }
        await Telemetry("login-succeeded",user.Id);
        if(onboarding)return Ok(new{account.Id,account.Role,account.Email,account.AuthenticationStatus,next="/org/html/registration-pending.html"});
        if(account.Role=="Organization"){
            var member=await HttpContext.RequestServices.GetRequiredService<Wusool.Application.Catalog.IOrganizationAccess>().ContextAsync(user.Id,HttpContext.RequestAborted);
            if(member!=null&&await HttpContext.RequestServices.GetRequiredService<Wusool.Application.Billing.ISubscriptions>().CurrentAsync(member.OrganizationId,HttpContext.RequestAborted)==null)
                return Ok(new{account.Id,account.Role,account.Email,account.AuthenticationStatus,next="/org/html/subscription-plans.html"});
        }
        return Ok(account);
    }

    [Authorize]
    [HttpGet("/api/auth/me")]
    public async Task<IActionResult> Me()
    {
        if (!Configured) return Failure(503, "AUTHENTICATION_UNAVAILABLE", "Authentication storage is not configured.");
        var user = await Users.GetUserAsync(User);
        var account = user is null ? null : await Accounts.ReadAsync(user);
        if (account is null) return Unauthorized();
        return Ok(account);
    }

    [Authorize]
    [HttpPost("/api/auth/logout")]
    public async Task<IActionResult> Logout()
    {
        var owner=User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        await SignIns.SignOutAsync();
        await Telemetry("logout-succeeded",owner);
        return NoContent();
    }

    private Task Telemetry(string name,string? id)=>HttpContext.RequestServices.GetRequiredService<IAuthenticationTelemetry>().Record(name,id,HttpContext.TraceIdentifier,HttpContext.RequestAborted);
    private IActionResult InvalidCredentials() => Failure(401, "INVALID_CREDENTIALS", "The email or password is incorrect.");
    private ObjectResult Failure(int status, string code, string detail)
    {
        // The foundation ProblemDetails factory already adds code/traceId.
        // Construct this explicit business-code result without duplicate additions.
        var problem = new ProblemDetails
        {
            Status = status, Title = "Authentication could not be completed.", Detail = detail
        };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem)
        {
            StatusCode = status, ContentTypes = { "application/problem+json" }
        };
    }
}
