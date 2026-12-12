using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Authentication;

namespace Wusool.Web.Controllers.Api;

[Authorize,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None),EnableRateLimiting("authentication")]
public sealed class AccountMfaController(UserManager<IdentityUser> users,SignInManager<IdentityUser> signIns,WusoolDbContext db,AdminSecurity security,EmailOtp emailOtp,IConfiguration config):ApiControllerBase
{
 public sealed record Proof([Required,MaxLength(1024)]string CurrentPassword,[RegularExpression("^[0-9]{6}$")]string? AuthenticatorCode=null,[RegularExpression("^[0-9]{6}$")]string? EmailCode=null,[RegularExpression("^[a-f0-9]{32}$")]string? EmailChallengeId=null);
 string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)!;
 async Task<IActionResult> Run(Func<Task<IActionResult>> action)
 {try{return await action();}catch(ResourceFailure e){return StatusCode(e.Status,new ProblemDetails{Status=e.Status,Title=e.Message,Extensions={ ["code"]=e.Code }});}catch(Exception e)when(e is System.Data.Common.DbException or DbUpdateException){return Problem(statusCode:503,title:"Security persistence could not be verified.");}}
 async Task<IdentityUser> Owner()
 {
  var user=await users.GetUserAsync(User)??throw new ResourceFailure(401,"UNAUTHENTICATED","Identity required.");
  if(await users.IsLockedOutAsync(user)||await db.AccountSecurityStates.AnyAsync(s=>s.UserId==user.Id&&s.DisabledAt!=null))throw new ResourceFailure(403,"FORBIDDEN","Account is unavailable.");
  return user;
 }
 async Task<IdentityUser> Password(Proof input)
 {
  var user=await Owner();
  if(!user.EmailConfirmed)throw new ResourceFailure(403,"EMAIL_VERIFICATION_REQUIRED","Verify the account's email first.");
  var checkedPassword=await signIns.CheckPasswordSignInAsync(user,input.CurrentPassword,true);
  if(!checkedPassword.Succeeded)throw new ResourceFailure(403,"REAUTHENTICATION_REJECTED","Authentication could not be verified.");
  return user;
 }
 [HttpGet("/api/auth/security-context")]
 public Task<IActionResult> Context(CancellationToken ct)=>Run(async()=>{
  var user=await Owner();var admin=(await users.GetRolesAsync(user)).SequenceEqual(new[]{"Admin"});
  var granted=admin?await(from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id join rp in db.RolePermissions on role.Id equals rp.RoleId join p in db.PermissionDefinitions on rp.PermissionId equals p.Id where ur.UserId==user.Id&&role.Name=="Admin" select p.Code).Distinct().ToArrayAsync(ct):[];
  return Ok(new{user.EmailConfirmed,mfaEnabled=EmailOtpPolicy.Enabled(config)?user.EmailConfirmed:await users.GetTwoFactorEnabledAsync(user),mfaMethod=EmailOtpPolicy.Enabled(config)?"email":"authenticator",admin,permissionCodes=granted,stepUpMinutes=5});
 });
 [HttpPost("/api/auth/mfa/setup"),RequestSizeLimit(8192)]
 public Task<IActionResult> Setup(Proof input)=>Run(async()=>{
  if(EmailOtpPolicy.Enabled(config))return StatusCode(410,new{code="EMAIL_MFA_ACTIVE",message="Email verification is used; authenticator enrollment is unavailable."});
  var user=await Password(input);
  if(await users.GetTwoFactorEnabledAsync(user))throw new ResourceFailure(409,"MFA_ALREADY_ENABLED","Existing authenticator cannot be reset through enrollment.");
  // Reuse an in-progress key. Repeated setup must not invalidate another tab's enrollment.
  var key=await users.GetAuthenticatorKeyAsync(user);
  if(string.IsNullOrEmpty(key))
  {
   if(!(await users.ResetAuthenticatorKeyAsync(user)).Succeeded)
    throw new ResourceFailure(409,"MFA_SETUP_FAILED","Authenticator setup was not persisted.");
   key=await users.GetAuthenticatorKeyAsync(user);
   try
   {
    await signIns.RefreshSignInAsync(user);
   }
   catch(ServerAccountContextRejectedException)
   {
    if(!HttpContext.RequestAborted.IsCancellationRequested)await signIns.SignOutAsync();
    return Unauthorized();
   }
  }
  return Ok(new{sharedKey=key,authenticatorUri=$"otpauth://totp/{Uri.EscapeDataString("WUSOOL:"+user.Email)}?secret={Uri.EscapeDataString(key!)}&issuer=WUSOOL&digits=6&period=30"});
 });
 [HttpPost("/api/auth/mfa/confirm"),RequestSizeLimit(8192)]
 public Task<IActionResult> Confirm(Proof input)=>Run(async()=>{
  if(EmailOtpPolicy.Enabled(config))return StatusCode(410,new{code="EMAIL_MFA_ACTIVE",message="Email verification is active."});
  var user=await Password(input);
  if(await users.GetTwoFactorEnabledAsync(user)||input.AuthenticatorCode==null||!await users.VerifyTwoFactorTokenAsync(user,users.Options.Tokens.AuthenticatorTokenProvider,input.AuthenticatorCode))
  {if(users.SupportsUserLockout)await users.AccessFailedAsync(user);throw new ResourceFailure(400,"MFA_CODE_REJECTED","Authenticator confirmation was rejected.");}
  await using var tx=await db.Database.BeginTransactionAsync();
  if(!(await users.SetTwoFactorEnabledAsync(user,true)).Succeeded||!(await users.UpdateSecurityStampAsync(user)).Succeeded)throw new ResourceFailure(409,"MFA_CONFIRM_FAILED","Enrollment was not committed.");
  await tx.CommitAsync();await signIns.SignOutAsync();return NoContent();
 });
 [HttpPost("/api/auth/admin-step-up"),RequestSizeLimit(8192)]
 public Task<IActionResult> StepUp(Proof input,CancellationToken ct)=>Run(async()=>{
  if(EmailOtpPolicy.Enabled(config)){
   var emailUser=await Password(input);await security.ActiveAdmin(emailUser.Id,ct);await security.RequireMfaIdentity(HttpContext,ct);
   var binding=User.FindFirstValue(BoundAccountSession.IdClaim)??throw new ResourceFailure(401,"UNAUTHENTICATED","A bound session is required.");
   if(input.EmailCode==null){var challengeId=await emailOtp.Issue(emailUser,"step-up",binding,ct);return Ok(new{state="email-code-required",challengeId,expiresInSeconds=300});}
   if(!await emailOtp.Verify(emailUser,"step-up",binding,input.EmailChallengeId,input.EmailCode,ct))throw new ResourceFailure(403,"EMAIL_CODE_INVALID","The email code is invalid, expired or already used.");
   security.Issue(HttpContext,emailUser);return Ok(new{verified=true,expiresInSeconds=300});
  }
  if(input.AuthenticatorCode==null)throw new ResourceFailure(400,"MFA_CODE_REQUIRED","Authenticator code required.");
  var user=await security.Proof(Actor,input.CurrentPassword,input.AuthenticatorCode,ct);security.Issue(HttpContext,user);return Ok(new{verified=true,expiresInSeconds=300});
 });
}
