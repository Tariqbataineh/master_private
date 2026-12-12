using System.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Communication;
using Wusool.Infrastructure.Catalog;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Profiles;

public sealed record OrganizationLoginState(Guid OrganizationId,string? UserId,string State,bool Registered,bool CanSignIn);

// Real pending Identity records, not temporary passwords or browser-owned accounts.
public sealed class OrganizationLoginProvisioning(WusoolDbContext db,UserManager<IdentityUser> users,RoleManager<IdentityRole> roles,IRegistrationEmail email,IAccountEmail recovery,IDataProtectionProvider protection,IHostEnvironment environment)
{
 public const string Channel="organization-login-invitation-v1";
 readonly IDataProtector protector=protection.CreateProtector("Wusool.OrganizationLoginInvitation.v1");
 static Guid Key(Guid organization)=>NotificationEmailStaging.Key("organization-login-invitation|"+organization.ToString("D"));
 public static bool Deliverable(string? address){if(address is null||!SmtpEmailTransport.Mailbox(address))return false;var domain=address[(address.LastIndexOf('@')+1)..].ToLowerInvariant();return domain.Contains('.')&&!new[]{"test","invalid","example","localhost"}.Any(t=>domain==t||domain.EndsWith("."+t,StringComparison.Ordinal));}
 static ResourceFailure Invalid(string message)=>new(409,"ORGANIZATION_LOGIN_CONFLICT",message);
 void Audit(string actor,string action,Guid org,string reason)=>db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor,Action=action,ResourceType="organization",ResourceId=org.ToString(),Reason=reason,OccurredAt=DateTimeOffset.UtcNow});
 public async Task<OrganizationLoginState> Provision(Guid organization,Guid expected,string actor,string reason,CancellationToken ct)
 {
  if(string.IsNullOrWhiteSpace(reason)||reason.Length>2000)throw new ResourceFailure(400,"REASON_REQUIRED","An authorization reason is required.");
  if(!await roles.RoleExistsAsync("Organization"))throw new ResourceFailure(503,"ROLE_UNAVAILABLE","The Organization role must already be provisioned.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await CatalogLimits.LockOrganization(db,organization,ct);
  var org=await db.Set<Organization>().SingleOrDefaultAsync(o=>o.Id==organization&&!o.IsDeleted,ct)??throw new ResourceFailure(404,"NOT_FOUND","Organization unavailable.");
  if(org.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Organization changed; reload.");
  if(org.Status!="active"||org.ApprovalStatus!="approved")throw Invalid("Approve the organization before inviting its primary representative.");
  var primary=org.RepresentativeUserId==null?null:await users.FindByIdAsync(org.RepresentativeUserId);
  var address=(primary?.Email??org.ContactEmail)?.Trim();
  if(!SmtpEmailTransport.Mailbox(address)){await tx.CommitAsync(ct);return new(organization,null,"email-required",false,false);}
  var user=primary??await users.FindByEmailAsync(address!);var assigned=user==null?Array.Empty<string>():(await users.GetRolesAsync(user)).ToArray();
  if(assigned.Contains("Admin",StringComparer.Ordinal)){await tx.CommitAsync(ct);return new(organization,null,"admin-email-conflict",false,false);}
  if(assigned.Length>1||assigned.Any(r=>r is not("User" or "Organization")))throw Invalid("Ambiguous or unsupported identity role.");
  if(user!=null&&org.RepresentativeUserId==user.Id&&user.EmailConfirmed&&await users.HasPasswordAsync(user)&&await db.Set<OrganizationMembership>().AnyAsync(m=>m.OrganizationId==organization&&m.UserId==user.Id&&m.Active,ct)){await tx.CommitAsync(ct);return new(organization,user.Id,"registered",true,true);}
  if(org.RepresentativeUserId!=null&&org.RepresentativeUserId!=user?.Id)throw Invalid("The organization already has a different primary representative.");
  if(user!=null&&await db.Set<OrganizationMembership>().AnyAsync(m=>m.UserId==user.Id&&m.Active&&m.OrganizationId!=organization,ct))throw Invalid("The account already represents another organization.");
  var key=Key(organization);var invitation=await db.DeliveryOutbox.SingleOrDefaultAsync(x=>x.Id==key,ct);
  if(user!=null&&await db.DeliveryOutbox.AnyAsync(x=>x.Channel==Channel&&x.RecipientUserId==user.Id&&x.Id!=key&&x.State!="activated",ct))throw Invalid("The account already has a pending invitation for another organization.");
  if(user==null&&invitation?.RecipientUserId is string pendingId){var pending=await users.FindByIdAsync(pendingId);if(pending!=null&&!pending.EmailConfirmed&&!await users.HasPasswordAsync(pending)&&(await users.GetRolesAsync(pending)).Count==0){if(!(await users.SetEmailAsync(pending,address)).Succeeded||!(await users.SetUserNameAsync(pending,address)).Succeeded||!(await users.UpdateSecurityStampAsync(pending)).Succeeded)throw Invalid("Pending email update failed.");user=pending;}}
  if(user!=null&&assigned.Length==0&&org.RepresentativeUserId!=user.Id&&(invitation==null||invitation.RecipientUserId!=user.Id))throw Invalid("An unrelated pending registration must be completed before organization assignment.");
  if(user==null){user=new IdentityUser{UserName=address,Email=address,EmailConfirmed=false};if(!(await users.CreateAsync(user)).Succeeded)throw Invalid("Pending account could not be registered.");}
  if(invitation==null){invitation=new DeliveryOutbox{Id=key,Channel=Channel};db.Add(invitation);}
  if(invitation.RecipientUserId!=null&&invitation.RecipientUserId!=user.Id)throw Invalid("An invitation already belongs to another account; review it before changing ownership.");
  invitation.RecipientUserId=user.Id;invitation.Destination=address!;invitation.ProtectedPayload=protector.Protect(organization.ToByteArray());
  if(invitation.State is not("confirmation-smtp-accepted" or "email-confirmed-awaiting-password" or "password-setup-smtp-accepted" or "activated"))invitation.State=Deliverable(address)?"confirmation-queued":"email-update-required";
  Audit(actor,"prepare-organization-login",organization,reason+"; "+invitation.State+". No password, verified email, portal role, membership or subscription granted.");
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(organization,user.Id,invitation.State,true,false);
 }
 public async Task Dispatch(Guid organization,CancellationToken ct)
 {
  if(!email.IsConfigured)return;
  DeliveryOutbox row;IdentityUser user;
  await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){
   await CatalogLimits.LockOrganization(db,organization,ct);
   row=await db.DeliveryOutbox.SingleAsync(x=>x.Id==Key(organization)&&x.Channel==Channel,ct);if(row.State!="confirmation-queued"){await tx.CommitAsync(ct);return;}
   user=await users.FindByIdAsync(row.RecipientUserId!)??throw Invalid("Pending identity unavailable.");if(user.Email!=row.Destination||!Deliverable(row.Destination)||await users.IsInRoleAsync(user,"Admin"))throw Invalid("Invitation recipient changed or is ineligible.");
   row.State="confirmation-sending";row.Attempts++;await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  }
  var accepted=false;try{await email.SendConfirmationAsync(user.Email!,user.Id,await users.GenerateEmailConfirmationTokenAsync(user),ct);accepted=true;}catch(ResourceFailure){/* Sending uncertainty remains explicit and is never auto-retried. */}
  row.State=accepted?"confirmation-smtp-accepted":"confirmation-unconfirmed";row.SentAt=accepted?DateTimeOffset.UtcNow:null;row.LastErrorCode=accepted?null:"SMTP_UNCONFIRMED";await db.SaveChangesAsync(CancellationToken.None);
 }
 public async Task DispatchPending(CancellationToken ct)
 {
  if(!email.IsConfigured)return;
  var rows=await db.DeliveryOutbox.AsNoTracking().Where(x=>x.Channel==Channel&&x.State=="confirmation-queued").OrderBy(x=>x.CreatedAt).Take(10).Select(x=>new{x.Id,x.ProtectedPayload}).ToArrayAsync(ct);
  foreach(var row in rows){Guid organization;try{organization=new Guid(protector.Unprotect(row.ProtectedPayload));}catch(Exception e)when(e is System.Security.Cryptography.CryptographicException or ArgumentException){var invalid=await db.DeliveryOutbox.SingleAsync(x=>x.Id==row.Id,ct);invalid.State="invitation-invalid";invalid.LastErrorCode="PAYLOAD_INVALID";await db.SaveChangesAsync(ct);continue;}await Dispatch(organization,ct);}
 }
 async Task<Organization> BoundOrganization(DeliveryOutbox row,IdentityUser user,CancellationToken ct)
 {
  Guid id;try{id=new Guid(protector.Unprotect(row.ProtectedPayload));}catch(Exception e)when(e is System.Security.Cryptography.CryptographicException or ArgumentException){throw Invalid("Invitation requires review.");}
  var org=await db.Set<Organization>().SingleOrDefaultAsync(o=>o.Id==id&&!o.IsDeleted&&o.Status=="active"&&o.ApprovalStatus=="approved",ct)??throw Invalid("Organization is not active and approved.");
  if(user.Email!=row.Destination||(org.RepresentativeUserId==null&&org.ContactEmail?.Trim()!=row.Destination)||!Deliverable(row.Destination)||org.RepresentativeUserId!=null&&org.RepresentativeUserId!=user.Id||await users.IsLockedOutAsync(user)||await db.AccountSecurityStates.AnyAsync(a=>a.UserId==user.Id&&a.DisabledAt!=null,ct)||await users.IsInRoleAsync(user,"Admin"))throw Invalid("Invitation is not valid for this representative.");
  return org;
 }
 async Task Activate(DeliveryOutbox row,IdentityUser user,Organization org,CancellationToken ct,bool terms=false)
 {
  if(!user.EmailConfirmed||!await users.HasPasswordAsync(user))throw Invalid("Verify the email and set a private password first.");
  if(await db.Set<OrganizationMembership>().AnyAsync(m=>m.UserId==user.Id&&m.Active&&m.OrganizationId!=org.Id,ct))throw Invalid("Ambiguous representative scope.");
  var assigned=await users.GetRolesAsync(user);if(assigned.Count==0){
   if(!terms)throw new ResourceFailure(400,"TERMS_REQUIRED","Accept the account terms before activating organization access.");
   var consent=await db.Set<Wusool.Domain.Profiles.UserRegistration>().SingleOrDefaultAsync(x=>x.UserId==user.Id,ct);
   if(consent==null){consent=new(){UserId=user.Id,RequestedAt=row.CreatedAt,ConsentDocumentHash=System.Security.Cryptography.SHA256.HashData(await System.IO.File.ReadAllBytesAsync(Path.Combine(environment.ContentRootPath,"Views/Public/register.cshtml"),ct))};db.Add(consent);}
   consent.ConfirmedAt??=DateTimeOffset.UtcNow;consent.Version=Guid.NewGuid();
  }else if(assigned.Count!=1||assigned[0] is not("User" or "Organization"))throw Invalid("Unsupported account role.");
  await OrganizationIdentityRole.AssignAsync(users,user);
  var member=await db.Set<OrganizationMembership>().SingleOrDefaultAsync(m=>m.OrganizationId==org.Id&&m.UserId==user.Id,ct);if(member==null){member=new OrganizationMembership{Id=Guid.NewGuid(),OrganizationId=org.Id,UserId=user.Id};db.Add(member);}member.Active=true;member.AllBranches=true;member.MembershipRole="owner";member.Version=Guid.NewGuid();org.RepresentativeUserId=user.Id;org.Version=Guid.NewGuid();row.State="activated";Audit(user.Id,"activate-organization-login",org.Id,"Representative verified email and established a private password. No paid entitlement granted.");await db.SaveChangesAsync(ct);
 }
 // Called inside the existing confirmation transaction. No manufactured email confirmation.
 public async Task<bool> TryConfirm(string userId,string token,CancellationToken ct)
 {
  var row=await db.DeliveryOutbox.SingleOrDefaultAsync(x=>x.Channel==Channel&&x.RecipientUserId==userId&&(x.State=="confirmation-smtp-accepted"||x.State=="confirmation-unconfirmed"),ct);if(row==null)return false;
  var user=await users.FindByIdAsync(userId)??throw Invalid("Account unavailable.");var org=await BoundOrganization(row,user,ct);
  if(!(await users.ConfirmEmailAsync(user,token)).Succeeded)throw new ResourceFailure(400,"INVALID_CONFIRMATION","Email confirmation is invalid or expired.");
  if(await users.HasPasswordAsync(user))await Activate(row,user,org,ct);else{row.State="email-confirmed-awaiting-password";Audit(user.Id,"confirm-organization-invitation",org.Id,"Verified mailbox; private password setup remains required.");await db.SaveChangesAsync(ct);}return true;
 }
 public async Task SendPasswordSetup(string userId,CancellationToken ct)
 {
  var row=await db.DeliveryOutbox.SingleOrDefaultAsync(x=>x.Channel==Channel&&x.RecipientUserId==userId&&x.State=="email-confirmed-awaiting-password",ct);if(row==null)return;
  var user=await users.FindByIdAsync(userId)??throw Invalid("Account unavailable.");await BoundOrganization(row,user,ct);
  try{await recovery.SendOrganizationSetupAsync(user.Email!,user.Id,await users.GeneratePasswordResetTokenAsync(user),ct);row.State="password-setup-smtp-accepted";row.SentAt=DateTimeOffset.UtcNow;row.LastErrorCode=null;}catch(ResourceFailure){row.LastErrorCode="PASSWORD_SETUP_UNCONFIRMED";}
  await db.SaveChangesAsync(CancellationToken.None);
 }
 public async Task CompleteAfterPasswordReset(string userId,CancellationToken ct,bool terms=false)
 {
  var row=await db.DeliveryOutbox.SingleOrDefaultAsync(x=>x.Channel==Channel&&x.RecipientUserId==userId&&(x.State=="email-confirmed-awaiting-password"||x.State=="password-setup-smtp-accepted"),ct);if(row==null)return;
  var user=await users.FindByIdAsync(userId)??throw Invalid("Account unavailable.");await Activate(row,user,await BoundOrganization(row,user,ct),ct,terms);
 }
}

