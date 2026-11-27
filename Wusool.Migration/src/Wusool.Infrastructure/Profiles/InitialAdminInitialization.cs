using System.Data;
using System.Net.Mail;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Wusool.Application.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Security;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Infrastructure.Profiles;

// LOCAL OPERATOR TOOL ONLY. Never registered as an HTTP service or startup seed.
// Exact owner-approved identity and grants; no submitted account/role/permission selectors.
public sealed class InitialAdminInitialization(WusoolDbContext db,UserManager<IdentityUser> users,RoleManager<IdentityRole> roles,ISmtpEmailTransport smtp,IConfiguration configuration)
{
 public const string Email="tariqbataineh124@gmail.com";
 public const string MarkerKey="security.initial-admin.v1";
 public static readonly string[] Permissions=["admin.read","admin.write","security.accounts.read","security.accounts.manage","security.permissions.manage","security.admins.manage"];
 public sealed record State(string UserId,string Email,string Phase,string Approval,DateTimeOffset ExpiresAt);
 static ResourceFailure Closed()=>new(409,"INITIALIZATION_CLOSED","Initialization is completed, expired, or requires independent operator review.");
 static void Result(IdentityResult result){if(!result.Succeeded)throw new ResourceFailure(409,"IDENTITY_CHANGE_REJECTED","Identity did not accept the change; no activation committed.");}
 void Audit(string actor,string action)=>db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor,Action=action,ResourceType="initial-admin",ResourceId=actor,Reason="Owner explicitly approved exact initial Admin identity and all six permission codes in this chat, 2026-11-08.",OccurredAt=DateTimeOffset.UtcNow});
 async Task<(PlatformSetting Marker,State State,IdentityUser User)> Pending(CancellationToken ct)
 {
  var marker=await db.Set<PlatformSetting>().SingleOrDefaultAsync(s=>s.Key==MarkerKey,ct)??throw Closed();var state=JsonSerializer.Deserialize<State>(marker.Value)??throw Closed();
  if(state.Email!=Email||state.Phase=="activated"||state.ExpiresAt<=DateTimeOffset.UtcNow)throw Closed();var user=await users.FindByIdAsync(state.UserId)??throw Closed();
  if(user.Email!=Email||user.UserName!=Email||await users.IsLockedOutAsync(user)||await db.AccountSecurityStates.AnyAsync(s=>s.UserId==user.Id&&s.DisabledAt!=null,ct)||await db.UserRoles.AnyAsync(ct)||await db.RolePermissions.AnyAsync(ct)||await db.Users.AnyAsync(u=>u.Id!=user.Id,ct))throw Closed();
  return(marker,state,user);
 }
 // Must be called under an authorized local operator session after SQL target/key checks.
 public async Task Begin(string approval,CancellationToken ct)
 {
  if(string.IsNullOrWhiteSpace(approval)||approval.Length>1000)throw new ResourceFailure(400,"APPROVAL_REQUIRED","An operator approval reference is required.");
  if(!smtp.IsConfigured||!EmailPublicOrigin.Valid(configuration))throw new ResourceFailure(503,"EMAIL_UNAVAILABLE","Configure real authenticated SMTP and HTTPS PublicOrigin before any account is created.");
  IdentityUser user;
  await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){
   var marker=await db.Set<PlatformSetting>().SingleOrDefaultAsync(s=>s.Key==MarkerKey,ct);
   if(marker!=null){var existing=await Pending(ct);if(existing.State.Phase!="email-pending"||existing.State.Approval!=approval)throw Closed();user=existing.User;}
   else{
    if(await db.Users.AnyAsync(ct)||await db.Roles.AnyAsync(ct)||await db.RolePermissions.AnyAsync(ct)||await db.PermissionDefinitions.AnyAsync(ct))throw Closed();
    user=new IdentityUser{Email=Email,UserName=Email,EmailConfirmed=false,LockoutEnabled=true};Result(await users.CreateAsync(user));
    db.Add(new PlatformSetting{Key=MarkerKey,ValueType="wusool.initial-admin.v1",Value=JsonSerializer.Serialize(new State(user.Id,Email,"email-pending",approval,DateTimeOffset.UtcNow.AddHours(24))),UpdatedById=user.Id});Audit(user.Id,"initial-admin-invitation-created");await db.SaveChangesAsync(ct);
   }
   await tx.CommitAsync(ct);
  }
  var token=await users.GenerateEmailConfirmationTokenAsync(user);
  using var mail=new MailMessage(configuration["RegistrationEmail:From"]!,Email,"WUSOOL initial Admin — verify your email / تأكيد البريد","You were explicitly approved as the initial WUSOOL Admin. Give this verification token ONLY to the private local WUSOOL initialization terminal. Never paste it in chat or a URL. This does not activate permissions. If unexpected, stop and contact the operator.\n\n"+token){BodyEncoding=System.Text.Encoding.UTF8,SubjectEncoding=System.Text.Encoding.UTF8};
  // Failure retains a passwordless, roleless pending identity. Retry is explicit, never automatic.
  await smtp.SendAsync(mail,ct);
 }
 public async Task<string> VerifyAndPrepare(string token,string password,CancellationToken ct)
 {
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var (marker,state,user)=await Pending(ct);
  if(state.Phase!="email-pending"||user.EmailConfirmed||await users.HasPasswordAsync(user)||await users.GetTwoFactorEnabledAsync(user))throw Closed();
  if(!(await users.VerifyUserTokenAsync(user,users.Options.Tokens.EmailConfirmationTokenProvider,UserManager<IdentityUser>.ConfirmEmailTokenPurpose,token))){throw new ResourceFailure(403,"EMAIL_PROOF_REJECTED","Actual delivered email proof required.");}
  if(password.Length is <6 or >1024||!password.Any(char.IsUpper)||!password.Any(char.IsDigit)||!password.Any(c=>c is '@' or '_'))throw new ResourceFailure(400,"PASSWORD_REJECTED","Choose a private password satisfying existing WUSOOL password rules.");
  Result(await users.ConfirmEmailAsync(user,token));Result(await users.AddPasswordAsync(user,password));Result(await users.ResetAuthenticatorKeyAsync(user));
  marker.Value=JsonSerializer.Serialize(state with{Phase="mfa-pending"});Audit(user.Id,"initial-admin-email-verified-password-set");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  return(await users.GetAuthenticatorKeyAsync(user))!;
 }
 public async Task<string> ResumeEnrollment(string password,CancellationToken ct)
 {
  var (_,state,user)=await Pending(ct);if(state.Phase!="mfa-pending"||!user.EmailConfirmed||!await users.CheckPasswordAsync(user,password))throw new ResourceFailure(403,"OWNER_PROOF_REQUIRED","Verified owner password required.");
  return(await users.GetAuthenticatorKeyAsync(user))??throw Closed(); // Never silently reset an existing key.
 }
 public async Task Activate(string password,string authenticatorCode,CancellationToken ct)
 {
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var (marker,state,user)=await Pending(ct);
  if(state.Phase!="mfa-pending"||!user.EmailConfirmed||!await users.HasPasswordAsync(user)||await users.GetTwoFactorEnabledAsync(user))throw Closed();
  if(!await users.CheckPasswordAsync(user,password)||!await users.VerifyTwoFactorTokenAsync(user,users.Options.Tokens.AuthenticatorTokenProvider,authenticatorCode))throw new ResourceFailure(403,"OWNER_PROOF_REJECTED","Private password and real enrolled-device code required.");
  if(await db.Roles.AnyAsync(ct)||await db.PermissionDefinitions.AnyAsync(ct))throw Closed();
  Result(await roles.CreateAsync(new IdentityRole("Admin")));Result(await users.SetTwoFactorEnabledAsync(user,true));Result(await users.AddToRoleAsync(user,"Admin"));Result(await users.UpdateSecurityStampAsync(user));
  var role=(await roles.FindByNameAsync("Admin"))!;foreach(var code in Permissions){var permission=new PermissionDefinition{Code=code,Description="Exact owner-approved initial Admin permission"};db.Add(permission);db.Add(new RolePermission{RoleId=role.Id,PermissionId=permission.Id});}
  marker.Value=JsonSerializer.Serialize(state with{Phase="activated"});Audit(user.Id,"initial-admin-activated-bootstrap-permanently-closed");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
 }
 const string RotationPurpose="Wusool.InitialAdmin.AuthenticatorRotation.v1";
 public async Task RequestAuthenticatorRotation(string password,CancellationToken ct)
 {
  var (_,state,user)=await Pending(ct);
  if(state.Phase!="mfa-pending"||!user.EmailConfirmed||await users.GetTwoFactorEnabledAsync(user)||!await users.CheckPasswordAsync(user,password))throw new ResourceFailure(403,"OWNER_PROOF_REQUIRED","Verified owner password and unactivated enrollment required.");
  if(!smtp.IsConfigured)throw new ResourceFailure(503,"EMAIL_UNAVAILABLE","Real email delivery is required for authenticator rotation.");
  var token=await users.GenerateUserTokenAsync(user,users.Options.Tokens.EmailConfirmationTokenProvider,RotationPurpose);
  using var mail=new MailMessage(configuration["RegistrationEmail:From"]!,Email,"WUSOOL — confirm pending authenticator rotation","Use this token ONLY in your private local rotate-authenticator command. Never share it in chat. This token does not activate Admin access.\n\n"+token);
  await smtp.SendAsync(mail,ct);
 }
 public async Task<string> RotatePendingAuthenticator(string password,string emailToken,CancellationToken ct)
 {
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var (marker,state,user)=await Pending(ct);
  if(state.Phase!="mfa-pending"||!user.EmailConfirmed||await users.GetTwoFactorEnabledAsync(user)||!await users.CheckPasswordAsync(user,password))throw new ResourceFailure(403,"OWNER_PROOF_REQUIRED","Verified owner password and unactivated enrollment required.");
  if(!await users.VerifyUserTokenAsync(user,users.Options.Tokens.EmailConfirmationTokenProvider,RotationPurpose,emailToken))throw new ResourceFailure(403,"EMAIL_PROOF_REJECTED","Fresh rotation-specific email proof required.");
  // Identity APIs only. Stamp rotation invalidates old email proofs/sessions; password is unchanged.
  Result(await users.ResetAuthenticatorKeyAsync(user));Result(await users.UpdateSecurityStampAsync(user));
  Audit(user.Id,"initial-admin-pending-authenticator-rotated-owner-email-proof");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  return(await users.GetAuthenticatorKeyAsync(user))!;
 }
}
