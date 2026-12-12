using System.ComponentModel.DataAnnotations;
using System.Data.Common;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Profiles;
using Wusool.Application.Catalog;
using Wusool.Domain.Profiles;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Web.Controllers.Api;

[Authorize,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AccountSecurityController(IConfiguration config):ApiControllerBase
{
    private UserManager<IdentityUser> Users=>HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
    private SignInManager<IdentityUser> SignIns=>HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>();
    private IAccountEmail Email=>HttpContext.RequestServices.GetRequiredService<IAccountEmail>();
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action)
    {
        if(string.IsNullOrWhiteSpace(config.GetConnectionString("Wusool")))return Problem(statusCode:503,title:"Account storage is unavailable.");
        try{return await action();}
        catch(ResourceFailure e){var problem=new ProblemDetails{Status=e.Status,Title=e.Message};problem.Extensions["code"]=e.Code;problem.Extensions["traceId"]=HttpContext.TraceIdentifier;return new ObjectResult(problem){StatusCode=e.Status,ContentTypes={"application/problem+json"}};}
        catch(Exception e)when(e is DbException or DbUpdateException){return Problem(statusCode:503,title:"Account persistence could not be confirmed.");}
    }
    private static bool Password(string p)=>p.Length is >=6 and <=1024&&p.Any(char.IsUpper)&&p.Any(char.IsDigit)&&p.Any(c=>c is '@' or '_');
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record PasswordChange([Required,MaxLength(1024)]string CurrentPassword,[Required,MaxLength(1024)]string NewPassword,[Required,MaxLength(1024)]string ConfirmPassword);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record PasswordProof([Required,MaxLength(1024)]string CurrentPassword);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record EmailRequest([Required,EmailAddress,MaxLength(254)]string Email);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record ConfirmationResend([Required,EmailAddress,MaxLength(254)]string Email,[MaxLength(1024)]string? CurrentPassword=null);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record ResetRequest([Required,MaxLength(450)]string UserId,[Required,MaxLength(4096)]string Token,[Required,MaxLength(1024)]string NewPassword,[Required,MaxLength(1024)]string ConfirmPassword,bool Terms=false);
    [EnableRateLimiting("authentication"),HttpPost("/api/auth/change-password"),RequestSizeLimit(16384)]
    public Task<IActionResult> Change(PasswordChange input)=>Execute(async()=>{
        var user=await Users.GetUserAsync(User);if(user is null)return Unauthorized();
        if(input.NewPassword!=input.ConfirmPassword||!Password(input.NewPassword)||input.NewPassword==input.CurrentPassword)return BadRequest();
        if(!(await Users.ChangePasswordAsync(user,input.CurrentPassword,input.NewPassword)).Succeeded)return BadRequest();
        // Identity changes the security stamp; every other cookie is rejected on
        // its next request by the existing zero-interval stamp validation.
        await SignIns.SignOutAsync();return NoContent();
    });
    [EnableRateLimiting("authentication"),HttpPost("/api/auth/revoke-sessions"),RequestSizeLimit(8192)]
    public Task<IActionResult> Revoke(PasswordProof input)=>Execute(async()=>{
        var user=await Users.GetUserAsync(User);if(user is null)return Unauthorized();
        if(!(await SignIns.CheckPasswordSignInAsync(user,input.CurrentPassword,lockoutOnFailure:true)).Succeeded)return BadRequest();
        if(!(await Users.UpdateSecurityStampAsync(user)).Succeeded)return Problem(statusCode:409,title:"Session revocation was not persisted.");
        await SignIns.SignOutAsync();return NoContent();
    });
    [AllowAnonymous,EnableRateLimiting("user-registration"),HttpPost("/api/auth/forgot-password"),RequestSizeLimit(8192)]
    public Task<IActionResult> Forgot(EmailRequest input,CancellationToken ct)=>Execute(async()=>{
        if(!Email.IsConfigured)return Problem(statusCode:503,title:"Email delivery is not configured. No message was sent.");
        var user=await Users.FindByEmailAsync(input.Email.Trim());
        if(user is not null&&user.EmailConfirmed&&await Users.HasPasswordAsync(user))
            try{await Email.SendResetAsync(user.Email!,user.Id,await Users.GeneratePasswordResetTokenAsync(user),ct);}catch(ResourceFailure e)when(e.Status==503){/* Same public acknowledgement for provider failure and absent accounts. */}
        // Truthful anti-enumeration acknowledgement, never a delivery claim.
        return Accepted(value:new{state="request-processed",message="Recovery was requested for any eligible account. This response does not confirm an account, SMTP acceptance or delivery."});
    });
    [AllowAnonymous,EnableRateLimiting("user-registration"),HttpPost("/api/auth/reset-password"),RequestSizeLimit(16384)]
    public Task<IActionResult> Reset(ResetRequest input,CancellationToken ct=default)=>Execute(async()=>{
        if(input.NewPassword!=input.ConfirmPassword||!Password(input.NewPassword))return BadRequest();
        var db=HttpContext.RequestServices.GetRequiredService<WusoolDbContext>();
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var user=await Users.FindByIdAsync(input.UserId);
        if(user is null||!user.EmailConfirmed||!(await Users.ResetPasswordAsync(user,input.Token,input.NewPassword)).Succeeded)return BadRequest();
        await HttpContext.RequestServices.GetRequiredService<Wusool.Infrastructure.Profiles.OrganizationLoginProvisioning>().CompleteAfterPasswordReset(user.Id,ct,input.Terms);
        await HttpContext.RequestServices.GetRequiredService<Wusool.Infrastructure.Profiles.AdminUserInvitations>().CompleteAfterPasswordReset(user.Id,input.Terms,ct);
        await tx.CommitAsync(ct);await SignIns.SignOutAsync();return NoContent();
    });
    [AllowAnonymous,EnableRateLimiting("user-registration"),HttpPost("/api/auth/resend-confirmation"),RequestSizeLimit(8192)]
    public Task<IActionResult> Resend(ConfirmationResend input,CancellationToken ct)=>Execute(async()=>{
        var sender=HttpContext.RequestServices.GetRequiredService<IRegistrationEmail>();
        if(!sender.IsConfigured)return Problem(statusCode:503,title:"Email delivery is not configured. No message was sent.");
        var user=await Users.FindByEmailAsync(input.Email.Trim());
        if(input.CurrentPassword is not null){
            var eligible=user is not null&&!user.EmailConfirmed&&(await Users.GetRolesAsync(user)).Count==0&&
                !await HttpContext.RequestServices.GetRequiredService<WusoolDbContext>().AccountSecurityStates.AnyAsync(s=>s.UserId==user.Id&&s.DisabledAt!=null,ct)&&
                await HttpContext.RequestServices.GetRequiredService<WusoolDbContext>().Set<UserRegistration>().AsNoTracking().AnyAsync(r=>r.UserId==user.Id&&r.ConfirmedAt==null,ct);
            if(eligible&&(await SignIns.CheckPasswordSignInAsync(user!,input.CurrentPassword,lockoutOnFailure:true)).Succeeded){
                await sender.SendConfirmationAsync(user!.Email!,user.Id,await Users.GenerateEmailConfirmationTokenAsync(user),ct);
                return Accepted(value:new{state="email-confirmation-required",delivery="accepted-by-smtp"});
            }
            return Accepted(value:new{state="request-processed",message="Confirmation was requested for any eligible pending registration; this does not confirm delivery."});
        }
        if(user is not null&&!user.EmailConfirmed&&(await Users.GetRolesAsync(user)).Count==0&&await HttpContext.RequestServices.GetRequiredService<WusoolDbContext>().Set<UserRegistration>().AsNoTracking().AnyAsync(r=>r.UserId==user.Id&&r.ConfirmedAt==null,ct))
            try{await sender.SendConfirmationAsync(user.Email!,user.Id,await Users.GenerateEmailConfirmationTokenAsync(user),ct);}catch(ResourceFailure e)when(e.Status==503){/* Provider failures cannot identify registered email addresses. */}
        return Accepted(value:new{state="request-processed",message="Confirmation was requested for any eligible pending registration; this does not confirm delivery."});
    });
}

