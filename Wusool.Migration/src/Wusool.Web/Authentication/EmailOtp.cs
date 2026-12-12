using System.Data;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Profiles;
namespace Wusool.Web.Authentication;

public static class EmailOtpPolicy
{
 public static bool RequireAtSignIn(IConfiguration config)=>config.GetValue("Authentication:RequireSignInCode", true);
 // Cut over explicitly after real SMTP and the email-policy tests are verified.
 // Once enabled, missing SMTP fails closed; it never falls back to password-only.
 public static bool Enabled(IConfiguration config)=>config.GetValue<bool>("Authentication:EmailOtpEnabled");
}
public interface IEmailOtpSender {bool IsConfigured{get;}Task Send(string email,string code,CancellationToken ct);}
public sealed class SmtpEmailOtpSender(ISmtpEmailTransport smtp,IConfiguration config):IEmailOtpSender
{
 public bool IsConfigured=>smtp.IsConfigured;
 public async Task Send(string email,string code,CancellationToken ct){
  if(!IsConfigured)throw new ResourceFailure(503,"EMAIL_UNAVAILABLE","Authenticated SMTP must be configured before email sign-in.");
  using var message=new MailMessage(config["RegistrationEmail:From"]!,email,"WUSOOL — Sign-in verification / رمز التحقق","Your WUSOOL verification code is: "+code+"\nExpires in 5 minutes. Use only on WUSOOL; never share it.\nرمز التحقق صالح لخمس دقائق. لا تشاركه مع أي شخص."){SubjectEncoding=Encoding.UTF8,BodyEncoding=Encoding.UTF8};await smtp.SendAsync(message,ct);
 }
}
// Existing Identity token storage only. OTP hashes are additionally DPAPI-protected
// by the application's persistent Data Protection provider; no schema or account grants.
public sealed class EmailOtp(WusoolDbContext db,UserManager<IdentityUser> users,IDataProtectionProvider protection,IEmailOtpSender sender,TimeProvider clock)
{
 const string Provider="Wusool.EmailOtp.v1";
 readonly IDataProtector protector=protection.CreateProtector(Provider);
 // Code is kept only inside this data-protected token (never stored in clear) so a resend can repeat the SAME code.
 sealed record State(string Id,string Hash,string Stamp,string Email,string Binding,long Expires,long Sent,int Attempts,string? Code=null,int Sends=1);
 public const int ResendSeconds=30,MaxSends=5,LifetimeSeconds=300;
 string Name(string purpose)=>purpose is "login" or "step-up"?purpose:throw new InvalidOperationException("Unknown OTP purpose.");
 static string Hash(string id,string code)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id+":"+code)));
 async Task<State?> Read(IdentityUser user,string purpose){var raw=await users.GetAuthenticationTokenAsync(user,Provider,Name(purpose));if(raw==null)return null;try{return JsonSerializer.Deserialize<State>(protector.Unprotect(raw));}catch(Exception e)when(e is CryptographicException or JsonException){return null;}}
 async Task Write(IdentityUser user,string purpose,State state){if(!(await users.SetAuthenticationTokenAsync(user,Provider,Name(purpose),protector.Protect(JsonSerializer.Serialize(state)))).Succeeded)throw new ResourceFailure(409,"CHALLENGE_CHANGED","Verification state changed; request another code.");}
 void Audit(IdentityUser user,string action,string purpose)=>db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=user.Id,Action=action,ResourceType="email-verification-challenge",ResourceId=user.Id,Reason=purpose,OccurredAt=clock.GetUtcNow()});
 public async Task<string> Issue(IdentityUser user,string purpose,string binding,CancellationToken ct){
  if(!user.EmailConfirmed||!SmtpEmailTransport.Mailbox(user.Email))throw new ResourceFailure(403,"EMAIL_VERIFICATION_REQUIRED","Confirm ownership of your account email before signing in.");
  if(!sender.IsConfigured)throw new ResourceFailure(503,"EMAIL_UNAVAILABLE","Authenticated SMTP is unavailable; no code was sent.");
  var now=clock.GetUtcNow().ToUnixTimeSeconds();var id=Guid.NewGuid().ToString("N");var code=RandomNumberGenerator.GetInt32(1000000).ToString("D6");
  await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){
   var prior=await Read(user,purpose);if(prior!=null&&now-prior.Sent<60)throw new ResourceFailure(429,"EMAIL_CODE_THROTTLED","Wait 60 seconds before requesting another code.");
   await Write(user,purpose,new(id,Hash(id,code),user.SecurityStamp??"",user.Email!,binding,now+LifetimeSeconds,now,0,code,1));Audit(user,"email-code-requested",purpose);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  }
  await sender.Send(user.Email!,code,ct);return id; // Return only after actual transport acceptance.
 }
 /// <summary>Re-sends the SAME code for the same, still-valid challenge (no new sign-in attempt) and gives it a fresh
 /// five-minute window. Returns null when the challenge is gone, expired, locked or from another device/stamp, so the
 /// caller starts a new challenge instead.</summary>
 public async Task<string?> Resend(IdentityUser user,string purpose,string binding,string? id,CancellationToken ct){
  if(id?.Length!=32)return null;
  if(!sender.IsConfigured)throw new ResourceFailure(503,"EMAIL_UNAVAILABLE","Authenticated SMTP is unavailable; no code was sent.");
  string code;
  await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct)){
   var state=await Read(user,purpose);var now=clock.GetUtcNow().ToUnixTimeSeconds();
   if(state==null||state.Id!=id||state.Code==null||state.Binding!=binding||state.Stamp!=(user.SecurityStamp??"")||state.Email!=user.Email||state.Expires<=now||state.Attempts>=5)return null;
   if(now-state.Sent<ResendSeconds)throw new ResourceFailure(429,"EMAIL_CODE_THROTTLED",$"Wait {ResendSeconds-(now-state.Sent)} seconds before resending the code.");
   if(state.Sends>=MaxSends)throw new ResourceFailure(429,"EMAIL_RESEND_LIMIT","This code was already sent several times. Sign in again to get a new code.");
   code=state.Code;
   await Write(user,purpose,state with{Sent=now,Expires=now+LifetimeSeconds,Sends=state.Sends+1});
   Audit(user,"email-code-resent",purpose);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  }
  await sender.Send(user.Email!,code,ct);
  return id;
 }
 public static string MaskEmail(string? email){
  if(string.IsNullOrEmpty(email)||!email.Contains('@'))return "";
  var at=email.IndexOf('@');var name=email[..at];
  return (name.Length<=2?name[..1]:name[..2])+new string('•',Math.Clamp(name.Length-2,1,6))+email[at..];
 }
 public async Task<bool> Verify(IdentityUser user,string purpose,string binding,string? id,string? code,CancellationToken ct){
  if(id?.Length!=32||code?.Length!=6||code.Any(c=>c<'0'||c>'9'))return false;
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var state=await Read(user,purpose);var now=clock.GetUtcNow().ToUnixTimeSeconds();
  if(state==null||state.Id!=id||state.Binding!=binding||state.Stamp!=(user.SecurityStamp??"")||!user.EmailConfirmed||state.Email!=user.Email||state.Expires<=now||state.Attempts>=5)return false;
  var valid=CryptographicOperations.FixedTimeEquals(Convert.FromHexString(state.Hash),Convert.FromHexString(Hash(id,code)));
  if(valid){if(!(await users.RemoveAuthenticationTokenAsync(user,Provider,Name(purpose))).Succeeded)throw new ResourceFailure(409,"CHALLENGE_CHANGED","Verification state changed.");Audit(user,"email-code-verified",purpose);}
  else{await Write(user,purpose,state with{Attempts=state.Attempts+1});Audit(user,"email-code-rejected",purpose);}
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return valid;
 }
}
