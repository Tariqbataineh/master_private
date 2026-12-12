using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Security;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Web.Authentication;

public static class AdminPermissions
{
 public static readonly string[] Codes=["admin.read","admin.write","security.accounts.read","security.accounts.manage","security.permissions.manage","security.admins.manage"];
 public static string For(string path,string method)
 {
  path=path.Replace("/admin/actions/admin/","/api/admin/",StringComparison.Ordinal);
  path=path.Replace("/admin/actions/organizations/","/api/organizations/",StringComparison.Ordinal);
  if(path.Contains("/login-access",StringComparison.Ordinal))return HttpMethods.IsGet(method)?"security.accounts.read":"security.accounts.manage";
  if(path.Contains("/security/permissions",StringComparison.Ordinal))return "security.permissions.manage";
  if(path.Contains("/security/privileged-requests",StringComparison.Ordinal))return "security.admins.manage";
  if(path.StartsWith("/api/admin/accounts",StringComparison.Ordinal)||path.StartsWith("/api/admin/security/",StringComparison.Ordinal)||path.Contains("/organization-registrations",StringComparison.Ordinal)||path.Contains("/representatives",StringComparison.Ordinal)||path.StartsWith("/api/admin/memberships",StringComparison.Ordinal))return HttpMethods.IsGet(method)?"security.accounts.read":"security.accounts.manage";
  return HttpMethods.IsGet(method)||HttpMethods.IsHead(method)?"admin.read":"admin.write";
 }
 public static bool Sensitive(string code)=>code is "security.accounts.manage" or "security.permissions.manage" or "security.admins.manage";
}

public sealed class AdminSecurity(WusoolDbContext db,UserManager<IdentityUser> users,IDataProtectionProvider protection,TimeProvider clock,IConfiguration configuration)
{
 public const string Cookie="__Host-Wusool.StepUp";
 readonly IDataProtector protector=protection.CreateProtector("Wusool.Admin.StepUp.v1");
 public async Task<bool> Granted(string userId,string code,CancellationToken ct)=>AdminPermissions.Codes.Contains(code)&&await (
  from ur in db.UserRoles.AsNoTracking() join role in db.Roles on ur.RoleId equals role.Id
  join rp in db.RolePermissions on role.Id equals rp.RoleId
  join permission in db.PermissionDefinitions on rp.PermissionId equals permission.Id
  where ur.UserId==userId&&role.Name=="Admin"&&permission.Code==code select rp.Id).AnyAsync(ct);
 public async Task<IdentityUser> ActiveAdmin(string id,CancellationToken ct)
 {
  var user=await users.FindByIdAsync(id)??throw new ResourceFailure(401,"UNAUTHENTICATED","Identity is unavailable.");
  var roles=await users.GetRolesAsync(user);
  if(roles.Count!=1||roles[0]!="Admin"||await users.IsLockedOutAsync(user)||await db.Set<AccountSecurityState>().AnyAsync(s=>s.UserId==id&&s.DisabledAt!=null,ct))
   throw new ResourceFailure(403,"FORBIDDEN","An active unambiguous Admin identity is required.");
  return user;
 }
 public async Task<IdentityUser> Proof(string id,string password,string code,CancellationToken ct)
 {
  var user=await ActiveAdmin(id,ct);
  if(!user.EmailConfirmed||(!EmailOtpPolicy.Enabled(configuration)&&!await users.GetTwoFactorEnabledAsync(user)))throw new ResourceFailure(403,"MFA_ENROLLMENT_REQUIRED","Verify your email and enroll an authenticator before privileged operations.");
  if(!await users.CheckPasswordAsync(user,password)||!await users.VerifyTwoFactorTokenAsync(user,users.Options.Tokens.AuthenticatorTokenProvider,code))
  {
   if(users.SupportsUserLockout)await users.AccessFailedAsync(user);
   throw new ResourceFailure(403,"STEP_UP_REJECTED","Fresh authentication could not be verified.");
  }
  if(users.SupportsUserLockout)await users.ResetAccessFailedCountAsync(user);
  return user;
 }
 public async Task RequireMfaIdentity(HttpContext http,CancellationToken ct)
 {
  var id=http.User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Identity required.");
  var user=await ActiveAdmin(id,ct);
  if (!EmailOtpPolicy.RequireAtSignIn(configuration))
  {
   if (!user.EmailConfirmed) throw new ResourceFailure(403,"EMAIL_VERIFICATION_REQUIRED","Verify your email before continuing.");
   return;
  }
  if(!user.EmailConfirmed||(!EmailOtpPolicy.Enabled(configuration)&&!await users.GetTwoFactorEnabledAsync(user))||(!http.User.HasClaim("amr","mfa")||(EmailOtpPolicy.Enabled(configuration)&&!http.User.HasClaim("amr","email_otp"))))throw new ResourceFailure(403,"MFA_ENROLLMENT_REQUIRED","Verified email and second-factor sign-in are required. Sign in again using the active verification method.");
 }
 sealed record Ticket(string UserId,string SessionId,string Stamp,long Issued);
 public void Issue(HttpContext http,IdentityUser user)
 {
  var session=http.User.FindFirstValue(BoundAccountSession.IdClaim);
  if(session==null)throw new ResourceFailure(401,"UNAUTHENTICATED","A SQL-bound session is required.");
  var now=clock.GetUtcNow();
  http.Response.Cookies.Append(Cookie,protector.Protect(JsonSerializer.Serialize(new Ticket(user.Id,session,user.SecurityStamp!,now.ToUnixTimeSeconds()))),new CookieOptions{HttpOnly=true,Secure=true,SameSite=SameSiteMode.Strict,Path="/",Expires=now.AddMinutes(5),IsEssential=true});
 }
 // Only the registration decision endpoint substitutes its own server-side
 // administrator password check for the short-lived Security Center proof.
 // Keep this exact match (method, path, endpoint) to protect other admin actions.
 public static bool IsRegistrationDecision(HttpContext http)
 {
  if(!HttpMethods.IsPost(http.Request.Method))return false;
  var segments=(http.Request.Path.Value??string.Empty).Split('/',StringSplitOptions.RemoveEmptyEntries);
  if(segments.Length!=5 ||
     !segments[0].Equals("api",StringComparison.OrdinalIgnoreCase) ||
     !segments[1].Equals("admin",StringComparison.OrdinalIgnoreCase) ||
     !segments[2].Equals("organization-registrations",StringComparison.OrdinalIgnoreCase) ||
     !Guid.TryParse(segments[3],out _) ||
     !segments[4].Equals("review",StringComparison.OrdinalIgnoreCase))return false;
  var action=http.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
  return action?.ControllerTypeInfo.AsType()==typeof(Wusool.Web.Controllers.Api.OrganizationRegistrationController)
      && action.MethodInfo.Name=="Review";
 }
 public static bool IsAccountInvitation(HttpContext http)
 {
  if(!HttpMethods.IsPost(http.Request.Method))return false;
  var segments=(http.Request.Path.Value??string.Empty).Split('/',StringSplitOptions.RemoveEmptyEntries);
  if(segments.Length!=5 ||
     !segments[0].Equals("api",StringComparison.OrdinalIgnoreCase) ||
     !segments[1].Equals("admin",StringComparison.OrdinalIgnoreCase) ||
     !segments[2].Equals("organizations",StringComparison.OrdinalIgnoreCase) ||
     !Guid.TryParse(segments[3],out _) ||
     !segments[4].Equals("send-account-invitation",StringComparison.OrdinalIgnoreCase))return false;
  var action=http.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
  return action?.ControllerTypeInfo.AsType()==typeof(Wusool.Web.Controllers.Api.OrganizationAccountInvitationController)
      && action.MethodInfo.Name=="Send";
 }
 public async Task RequireRecent(HttpContext http,CancellationToken ct)
 {
  // Review checks the current admin password in its action. Do not demand
  // an unrelated authenticator/recent-auth ticket for this one operation.
  if(IsRegistrationDecision(http) || IsAccountInvitation(http))return;
  var id=http.User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Identity required.");
  var user=await ActiveAdmin(id,ct);
  if(!user.EmailConfirmed||(!EmailOtpPolicy.Enabled(configuration)&&!await users.GetTwoFactorEnabledAsync(user)))throw new ResourceFailure(403,"MFA_ENROLLMENT_REQUIRED","Verified email and enrolled authenticator are required.");
  Ticket? ticket=null;
  if(http.Request.Cookies.TryGetValue(Cookie,out var value))try{ticket=JsonSerializer.Deserialize<Ticket>(protector.Unprotect(value));}catch(Exception e)when(e is System.Security.Cryptography.CryptographicException or JsonException or FormatException){ }
  var now=clock.GetUtcNow().ToUnixTimeSeconds();
  if(ticket==null||ticket.UserId!=id||ticket.SessionId!=http.User.FindFirstValue(BoundAccountSession.IdClaim)||ticket.Stamp!=user.SecurityStamp||ticket.Issued>now||now-ticket.Issued>300)
   throw new ResourceFailure(403,"STEP_UP_REQUIRED","Confirm your password and verification code in Security Center; then retry the action.");
 }
}

/// <summary>One policy boundary for original API routes and their MVC aliases.
/// Role checks remain mandatory; stored permission codes cannot grant a portal role.</summary>
public sealed class AdminPermissionFilter: IAsyncAuthorizationFilter,IOrderedFilter
{
 public int Order=>500;
 public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
 {
  if(context.ActionDescriptor is not ControllerActionDescriptor action||context.Filters.OfType<IAllowAnonymousFilter>().Any()||action.MethodInfo.IsDefined(typeof(AllowAnonymousAttribute),true))return;
  var attributes=action.ControllerTypeInfo.GetCustomAttributes(typeof(AuthorizeAttribute),true).Cast<AuthorizeAttribute>().Concat(action.MethodInfo.GetCustomAttributes(typeof(AuthorizeAttribute),true).Cast<AuthorizeAttribute>());
  if(!attributes.Any(a=>(a.Roles??"").Split(',').Contains("Admin")))return;
  var http=context.HttpContext;if(http.User.Identity?.IsAuthenticated!=true||!http.User.IsInRole("Admin"))return; // Existing authorization produces 401/403.
  // Apply to every WUSOOL Admin controller regardless of its route spelling.
  // External application parts (including test probes) have their own policies.
  if(action.ControllerTypeInfo.Assembly!=typeof(AdminSecurity).Assembly)return;
  // Security Center is the owner's MFA enrollment / recent-auth entry point,
  // not an exception permitting any privileged business command.
  if(http.Request.Path=="/admin/html/admin-security-center.html")return;
  try
  {
   var guard=http.RequestServices.GetRequiredService<AdminSecurity>();
   var id=http.User.FindFirstValue(ClaimTypes.NameIdentifier)!;
   var path=http.Request.Path.Value!;
   var code=AdminPermissions.For(path,http.Request.Method);
   // Only registration review uses the action-scoped admin-password recheck.
   // Other Admin actions retain MFA and recent-auth requirements.
   var passwordConfirmedRegistrationReview = AdminSecurity.IsRegistrationDecision(http) || AdminSecurity.IsAccountInvitation(http);
   if(passwordConfirmedRegistrationReview)
    http.Response.Headers["X-Wusool-Review-Guard"]="password-only-v3";
   if(passwordConfirmedRegistrationReview)
    await guard.ActiveAdmin(id,http.RequestAborted);
   else
    await guard.RequireMfaIdentity(http,http.RequestAborted);
   if(!await guard.Granted(id,code,http.RequestAborted))throw new ResourceFailure(403,"PERMISSION_REQUIRED","An explicit existing Admin role permission is required: "+code);
   if(AdminPermissions.Sensitive(code)&&!passwordConfirmedRegistrationReview)
    await guard.RequireRecent(http,http.RequestAborted);
  }
  catch(ResourceFailure e){context.Result=new ObjectResult(new ProblemDetails{Status=e.Status,Title=e.Message,Extensions={ ["code"]=e.Code }}){StatusCode=e.Status};}
  catch(Exception e)when(e is DbException or DbUpdateException){context.Result=new ObjectResult(new ProblemDetails{Status=503,Title="Security storage could not be verified."}){StatusCode=503};}
 }
}

