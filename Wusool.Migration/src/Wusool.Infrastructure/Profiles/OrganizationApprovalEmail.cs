using System.Data;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Profiles;
using Wusool.Domain.Schema.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Profiles;

// One approval event, one durable SQL outbox entry. SMTP failure never reverses approval.
public sealed class OrganizationApprovalEmail(WusoolDbContext db,NotificationEmailStaging staging,ISmtpEmailTransport smtp,IConfiguration config)
{
 public const string Channel="organization-approval-v1";
 public static Guid Key(Guid request)=>NotificationEmailStaging.Key("organization-approval|"+request.ToString("D"));
 public async Task Queue(Guid request,string user,string email,CancellationToken ct)
 {
  var id=Key(request);
  if(db.DeliveryOutbox.Local.Any(x=>x.Id==id)||await db.DeliveryOutbox.AnyAsync(x=>x.Id==id,ct))return;
  if(!SmtpEmailTransport.Mailbox(email))throw new ResourceFailure(409,"APPROVAL_EMAIL_INVALID","A verified representative email is required.");
  db.Add(new DeliveryOutbox{Id=id,RecipientUserId=user,Destination=email,Channel=Channel,State="approval-queued",ProtectedPayload=staging.Protector.Protect(request.ToByteArray())});
 }
 public static MailMessage Compose(string from,string email,string organization,Uri origin)
 {
  var link=new Uri(origin,"org/html/organization-login.html?returnTo=%2Forg%2Fhtml%2Fsubscription-plans.html").AbsoluteUri;
  var message=new MailMessage(from,email,"WUSOOL — Organization approved / تمت الموافقة على مؤسستك",
   "تمت الموافقة على تسجيل مؤسستك: "+organization+".\nسجّل الدخول بحساب المؤسسة ثم أكمل اختيار خطة الاشتراك وإجراءات الدفع. الموافقة لا تعني تفعيل خطة مدفوعة.\n\nYour organization registration has been approved: "+organization+".\nSign in to your organization account, choose a subscription plan and complete the payment steps. Approval does not activate a paid plan.\n\n"+link){SubjectEncoding=Encoding.UTF8,BodyEncoding=Encoding.UTF8};
  message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.Body,Encoding.UTF8,"text/plain"));
  message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString("<!doctype html><html><body><div dir=\"rtl\"><h1>تمت الموافقة على مؤسستك</h1><p>"+WebUtility.HtmlEncode(organization)+"</p><p>سجّل الدخول ثم اختر خطة الاشتراك وأكمل إجراءات الدفع. الموافقة ليست تفعيلًا لخطة مدفوعة.</p><a href=\""+WebUtility.HtmlEncode(link)+"\">الدخول ومتابعة خطة المؤسسة</a></div><hr><p>Your organization is approved. Sign in to choose a plan and complete payment.</p></body></html>",Encoding.UTF8,"text/html"));
  return message;
 }
 public async Task<int> Dispatch(CancellationToken ct,Guid? request=null)
 {
  if(!smtp.IsConfigured||!EmailPublicOrigin.Valid(config))return 0;
  var key=request.HasValue?Key(request.Value):Guid.Empty;
  var ids=await db.DeliveryOutbox.AsNoTracking().Where(x=>x.Channel==Channel&&x.State=="approval-queued"&&(!request.HasValue||x.Id==key)).OrderBy(x=>x.CreatedAt).Take(10).Select(x=>x.Id).ToArrayAsync(ct);
  var accepted=0;
  foreach(var id in ids){DeliveryOutbox row;string? name=null;
   await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){
    row=await db.DeliveryOutbox.SingleAsync(x=>x.Id==id,ct);if(row.State!="approval-queued"){await tx.CommitAsync(ct);continue;}
    Guid source;try{source=new Guid(staging.Protector.Unprotect(row.ProtectedPayload));}catch(Exception e)when(e is CryptographicException or ArgumentException){row.State="approval-invalid";row.LastErrorCode="PAYLOAD_INVALID";await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);continue;}
    name=await db.Set<OrganizationRegistrationRequest>().AsNoTracking().Where(r=>r.Id==source&&r.State=="approved"&&r.UserId==row.RecipientUserId&&r.OrganizationId!=null&&
     db.Users.Any(u=>u.Id==r.UserId&&u.EmailConfirmed&&u.Email==row.Destination&&(!u.LockoutEnabled||u.LockoutEnd==null||u.LockoutEnd<=DateTimeOffset.UtcNow))&&
     !db.AccountSecurityStates.Any(s=>s.UserId==r.UserId&&s.DisabledAt!=null)&&
     db.UserRoles.Count(ur=>ur.UserId==r.UserId)==1&&db.UserRoles.Any(ur=>ur.UserId==r.UserId&&db.Roles.Any(role=>role.Id==ur.RoleId&&(role.Name=="User"||role.Name=="Organization")))&&
     db.Set<OrganizationMembership>().Any(m=>m.UserId==r.UserId&&m.OrganizationId==r.OrganizationId&&m.Active&&m.MembershipRole=="owner"&&m.AllBranches&&!m.Organization.IsDeleted&&m.Organization.Status=="active"&&m.Organization.ApprovalStatus=="approved"&&m.Organization.RepresentativeUserId==r.UserId))
     .Select(r=>r.Name).SingleOrDefaultAsync(ct);
    row.State=name==null?"approval-suppressed":"approval-sending";if(name!=null)row.Attempts++;
    await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
   }
   if(name==null)continue;
   // Claim before SMTP: an interrupted send is uncertain, never silently duplicated.
   var sent=false;try{using var message=Compose(config["RegistrationEmail:From"]!,row.Destination,name,new Uri(config["RegistrationEmail:PublicOrigin"]!));await smtp.SendAsync(message,ct);sent=true;}catch(ResourceFailure){/* Persist a truthful delivery state, without provider credentials. */}
   row.State=sent?"smtp-accepted":"approval-unconfirmed";row.SentAt=sent?DateTimeOffset.UtcNow:null;row.LastErrorCode=sent?null:"SMTP_UNCONFIRMED";
   await db.SaveChangesAsync(CancellationToken.None);if(sent)accepted++;
  }
  return accepted;
 }
}
