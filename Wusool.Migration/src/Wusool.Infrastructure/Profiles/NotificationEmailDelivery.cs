using System.Data;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Communication;
using Wusool.Domain.Schema.Security;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Profiles;

public sealed record NotificationEmailReference(string Kind,Guid Id);

// Stages only NEW business notifications in the SAME SaveChanges transaction.
// No polling/backfill of historical notifications, tokens, or message content.
public sealed class NotificationEmailStaging(IDataProtectionProvider protection)
{
 public static Guid Key(string value)=>new(SHA256.HashData(Encoding.UTF8.GetBytes(value)).AsSpan(0,16));
 public IDataProtector Protector {get;}=protection.CreateProtector("Wusool.NotificationEmail.v1");
 public void Stage(WusoolDbContext db)
 {
  var sources=db.ChangeTracker.Entries().Where(e=>e.State==EntityState.Added).Select(e=>e.Entity switch{
   UserNotification n=>new NotificationEmailReference("User",n.Id),
   AdminNotification n=>new NotificationEmailReference("Admin",n.Id),
   OrganizationNotification n=>new NotificationEmailReference("Organization",n.Id),_=>null}).Where(x=>x!=null).ToArray();
  foreach(var source in sources){var id=Key("notification-event|"+source!.Kind+"|"+source.Id);if(db.DeliveryOutbox.Local.Any(x=>x.Id==id))continue;
   db.Add(new DeliveryOutbox{Id=id,Channel="notification-event-v1",State="notification-pending",ProtectedPayload=Protector.Protect(JsonSerializer.SerializeToUtf8Bytes(source))});}
 }
}

public sealed class NotificationEmailDelivery(WusoolDbContext db,NotificationEmailStaging staging,ISmtpEmailTransport smtp,IConfiguration config)
{
 public bool Configured=>smtp.IsConfigured&&EmailPublicOrigin.Valid(config);
 static bool Category(OrganizationMembership m,string type)=>type switch{
  "branch" or "branch-review" or "review"=>m.NotifyBranchReviews!=false,
  "visit" or "booking" or "ticket"=>m.NotifyBookings!=false,
  "report" or "ai-report" or "accessibility"=>m.NotifyReports!=false,
  "payment" or "subscription"=>m.NotifyPayments!=false,_=>true};
 NotificationEmailReference Decode(DeliveryOutbox row)=>JsonSerializer.Deserialize<NotificationEmailReference>(staging.Protector.Unprotect(row.ProtectedPayload))??throw new JsonException();
 async Task<string[]> Recipients(NotificationEmailReference source,CancellationToken ct)
 {
  if(source.Kind=="User")return await db.Set<UserNotification>().AsNoTracking().Where(n=>n.Id==source.Id).Select(n=>n.OwnerId).ToArrayAsync(ct);
  if(source.Kind=="Admin")return await db.Set<AdminNotification>().AsNoTracking().Where(n=>n.Id==source.Id).Select(n=>n.RecipientId).ToArrayAsync(ct);
  if(source.Kind!="Organization")return [];
  var notice=await db.Set<OrganizationNotification>().AsNoTracking().Where(n=>n.Id==source.Id&&!n.IsDeleted).Select(n=>new{n.OrganizationId,n.BranchId,n.Type}).SingleOrDefaultAsync(ct);if(notice==null)return [];
  // Same branch scope, unambiguous membership and category choices as the portal.
  var members=await db.Set<OrganizationMembership>().AsNoTracking().Where(m=>m.OrganizationId==notice.OrganizationId&&m.Active&&m.NotifyEmail==true&&!m.Organization.IsDeleted&&m.Organization.Status=="active"&&m.Organization.ApprovalStatus=="approved"&&
   (notice.BranchId==null||m.AllBranches||m.Branches.Any(b=>b.BranchId==notice.BranchId))&&db.Set<OrganizationMembership>().Count(other=>other.UserId==m.UserId&&other.Active&&!other.Organization.IsDeleted)==1).ToListAsync(ct);
  return members.Where(m=>Category(m,notice.Type)).Select(m=>m.UserId).Distinct().ToArray();
 }
 async Task<Dictionary<string,string>> Eligible(string[] ids,string role,CancellationToken ct)
 {
  var now=DateTimeOffset.UtcNow;
  var rows=await db.Users.AsNoTracking().Where(u=>ids.Contains(u.Id)&&u.EmailConfirmed&&u.Email!=null&&(!u.LockoutEnabled||u.LockoutEnd==null||u.LockoutEnd<=now)&&
   !db.Set<AccountSecurityState>().Any(s=>s.UserId==u.Id&&s.DisabledAt!=null)&&
   db.UserRoles.Count(ur=>ur.UserId==u.Id)==1&&db.UserRoles.Any(ur=>ur.UserId==u.Id&&db.Roles.Any(r=>r.Id==ur.RoleId&&r.Name==role))).Select(u=>new{u.Id,u.Email}).ToListAsync(ct);
  return rows.Where(u=>SmtpEmailTransport.Mailbox(u.Email)).ToDictionary(u=>u.Id,u=>u.Email!);
 }
 public async Task<int> Dispatch(CancellationToken ct)
 {
  if(!Configured)return 0;
  var pending=await db.DeliveryOutbox.AsNoTracking().Where(r=>r.Channel=="notification-event-v1"&&r.State=="notification-pending").OrderBy(r=>r.CreatedAt).Take(20).Select(r=>r.Id).ToArrayAsync(ct);
  foreach(var id in pending)
  {
   await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
   var row=await db.DeliveryOutbox.SingleAsync(r=>r.Id==id,ct);if(row.State!="notification-pending"){await tx.CommitAsync(ct);continue;}
   try{
    var source=Decode(row);var recipients=await Recipients(source,ct);var eligible=await Eligible(recipients,source.Kind,ct);
    if(row.CreatedAt>=DateTimeOffset.UtcNow.AddHours(-24))foreach(var (recipient,email) in eligible){var key=NotificationEmailStaging.Key("notification-email|"+source.Kind+"|"+source.Id+"|"+recipient);db.Add(new DeliveryOutbox{Id=key,RecipientUserId=recipient,Channel="email-notification-v1",Destination=email,ProtectedPayload=row.ProtectedPayload.ToArray(),State="notification-ready"});}
    row.State="notification-expanded";
   }catch(Exception e)when(e is CryptographicException or JsonException){row.State="notification-invalid";row.LastErrorCode="PAYLOAD_INVALID";}
   await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  }
  var ready=await db.DeliveryOutbox.AsNoTracking().Where(r=>r.Channel=="email-notification-v1"&&r.State=="notification-ready").OrderBy(r=>r.CreatedAt).Take(20).Select(r=>r.Id).ToArrayAsync(ct);var accepted=0;
  foreach(var id in ready)
  {
   DeliveryOutbox row;NotificationEmailReference? source=null;string? address=null;
   await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){
    row=await db.DeliveryOutbox.SingleAsync(r=>r.Id==id,ct);if(row.State!="notification-ready"){await tx.CommitAsync(ct);continue;}
    try{source=Decode(row);var recipients=await Recipients(source,ct);var eligible=await Eligible(recipients,source.Kind,ct);eligible.TryGetValue(row.RecipientUserId??"",out address);}
    catch(Exception e)when(e is CryptographicException or JsonException){row.LastErrorCode="PAYLOAD_INVALID";}
    // Changed email, removed role/membership, opt-out or expiration suppresses queued delivery.
    if(address==null||address!=row.Destination||row.CreatedAt<DateTimeOffset.UtcNow.AddHours(-24))row.State="notification-suppressed";
    else{row.State="delivery-pending";row.Attempts++;}
    await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
   }
   if(row.State!="delivery-pending")continue;
   // Claim committed BEFORE SMTP. Crash/timeouts are terminal uncertainty, never auto-resend.
   var ok=false;try{
    var path=source!.Kind switch{"User"=>"user/html/notifications.html","Admin"=>"admin/html/admin-notifications.html",_=>"org/html/notifications.html"};
    using var message=new MailMessage(config["RegistrationEmail:From"]!,address!,"WUSOOL — New notification / إشعار جديد","You have a new Wusool notification. Sign in to view it. / لديك إشعار جديد، سجّل الدخول لعرضه.\n\n"+new Uri(new Uri(config["RegistrationEmail:PublicOrigin"]!),path).AbsoluteUri){SubjectEncoding=Encoding.UTF8,BodyEncoding=Encoding.UTF8};
    await smtp.SendAsync(message,ct);ok=true;
   }catch(ResourceFailure){/* No provider details, credentials, or private notification content logged. */}
   row.State=ok?"smtp-accepted":"delivery-unconfirmed";row.SentAt=ok?DateTimeOffset.UtcNow:null;row.LastErrorCode=ok?null:"SMTP_UNCONFIRMED";await db.SaveChangesAsync(CancellationToken.None);if(ok)accepted++;
  }
  return accepted;
 }
}
