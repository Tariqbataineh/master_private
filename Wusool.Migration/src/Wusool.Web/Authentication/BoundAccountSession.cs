using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Security;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.Authentication;
public interface IAccountSessionRegistry
{
 Task<bool> AccountAvailableAsync(string userId,CancellationToken ct);
 Task CreateAsync(AccountSession session,CancellationToken ct);
 Task<bool> ValidAsync(Guid id,string userId,byte[] hash,DateTimeOffset now,CancellationToken ct);
 Task RevokeAsync(Guid id,string userId,CancellationToken ct);
}
public sealed class SqlAccountSessionRegistry(WusoolDbContext db):IAccountSessionRegistry
{
 public Task<bool> AccountAvailableAsync(string userId,CancellationToken ct)=>db.AccountSecurityStates.AsNoTracking().AllAsync(s=>s.UserId!=userId||s.DisabledAt==null,ct);
 public async Task CreateAsync(AccountSession session,CancellationToken ct){db.Add(session);await db.SaveChangesAsync(ct);}
 public async Task<bool> ValidAsync(Guid id,string userId,byte[] hash,DateTimeOffset now,CancellationToken ct){     var stored=await db.Set<AccountSession>().AsNoTracking().Where(s=>s.Id==id&&s.UserId==userId&&s.RevokedAt==null&&s.ExpiresAt>now&&!db.AccountSecurityStates.Any(a=>a.UserId==userId&&a.DisabledAt!=null)).Select(s=>s.HandleHash).SingleOrDefaultAsync(ct);return stored!=null&&CryptographicOperations.FixedTimeEquals(stored,hash);}
 public async Task RevokeAsync(Guid id,string userId,CancellationToken ct){var s=await db.Set<AccountSession>().SingleOrDefaultAsync(s=>s.Id==id&&s.UserId==userId,ct);if(s!=null&&s.RevokedAt==null){s.RevokedAt=DateTimeOffset.UtcNow;await db.SaveChangesAsync(ct);}}
}
public static class BoundAccountSession
{
 public const string IdClaim="wusool:session-id",HandleClaim="wusool:session-handle";
 public static async Task SignIn(CookieSigningInContext context){
  var userId=context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier)??throw new InvalidOperationException("Identity required.");
  var now=(context.Options.TimeProvider??TimeProvider.System).GetUtcNow();var expires=context.Properties.ExpiresUtc??now.Add(context.Options.ExpireTimeSpan);context.Properties.IssuedUtc=now;context.Properties.ExpiresUtc=expires;
  var bytes=RandomNumberGenerator.GetBytes(32);var id=Guid.NewGuid();var row=new AccountSession{Id=id,UserId=userId,HandleHash=SHA256.HashData(bytes),IssuedAt=now,ExpiresAt=expires,LastSeenAt=now,DeviceLabel="Browser"};
  await context.HttpContext.RequestServices.GetRequiredService<IAccountSessionRegistry>().CreateAsync(row,context.HttpContext.RequestAborted);
  var identity=(ClaimsIdentity)context.Principal!.Identity!;foreach(var c in identity.FindAll(IdClaim).Concat(identity.FindAll(HandleClaim)).ToArray())identity.RemoveClaim(c);identity.AddClaim(new(IdClaim,id.ToString("N")));identity.AddClaim(new(HandleClaim,Convert.ToHexString(bytes)));
 }
 public static async Task<bool> Validate(CookieValidatePrincipalContext context){
  var principal=context.Principal!;var ids=principal.FindAll(IdClaim).ToArray();var handles=principal.FindAll(HandleClaim).ToArray();
  if(ids.Length!=1||handles.Length!=1||!Guid.TryParseExact(ids[0].Value,"N",out var id)||handles[0].Value.Length!=64)return false;
  byte[] handle;try{handle=Convert.FromHexString(handles[0].Value);}catch(FormatException){return false;}
  var uid=principal.FindFirstValue(ClaimTypes.NameIdentifier);if(uid==null)return false;
  var ct = context.HttpContext.RequestAborted;
  if (ct.IsCancellationRequested) return false;
  try
  {
   return await context.HttpContext.RequestServices.GetRequiredService<IAccountSessionRegistry>()
    .ValidAsync(id, uid, SHA256.HashData(handle), (context.Options.TimeProvider ?? TimeProvider.System).GetUtcNow(), ct);
  }
  catch (OperationCanceledException) when (ct.IsCancellationRequested)
  {
   return false;
  }
 }
 public static async Task SignOut(CookieSigningOutContext context){
  context.HttpContext.Response.Cookies.Delete(AdminSecurity.Cookie,new CookieOptions{Secure=true,HttpOnly=true,SameSite=SameSiteMode.Strict,Path="/"});
  var principal = context.HttpContext.User;
  var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
  if (userId != null && Guid.TryParseExact(principal.FindFirstValue(IdClaim), "N", out var sessionId))
  {
   // Signing out must invalidate the stored session even if the browser disconnects.
   var registry = context.HttpContext.RequestServices.GetRequiredService<IAccountSessionRegistry>();
   await registry.RevokeAsync(sessionId, userId, CancellationToken.None);
  }
 }
}
