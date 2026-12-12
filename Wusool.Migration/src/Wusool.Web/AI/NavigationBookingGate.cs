using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Bookings;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.AI;

// A lease is an expiring permission, never location evidence. SQL is rechecked on every use.
public sealed class NavigationBookingGate(WusoolDbContext db,IDataProtectionProvider protection)
{
 public sealed record Lease(Guid BookingId,Guid BranchId,string UserId,DateTimeOffset ExpiresAt);
 public async Task<bool> Eligible(Guid booking,Guid branch,string owner,CancellationToken ct)=>await db.Set<Booking>().AsNoTracking().AnyAsync(b=>b.Id==booking&&b.BranchId==branch&&b.UserId==owner&&!b.IsDeleted&&!b.ScheduleBlocked&&!b.ScheduleConflict&&b.Status=="in-progress"&&b.JourneyState=="serving"&&b.VerifiedById!=null&&b.VerifiedAt!=null&&b.PassUsedAt!=null&&b.ReceivedAt!=null&&b.CompletedAt==null&&b.CancelledAt==null,ct);
 public string Issue(Lease lease)=>protection.CreateProtector("Wusool.Navigation.BookingLease.v1").Protect(JsonSerializer.Serialize(lease));
 public Lease? Read(string value,string owner){if(value.Length is <1 or >4096)return null;try{var lease=JsonSerializer.Deserialize<Lease>(protection.CreateProtector("Wusool.Navigation.BookingLease.v1").Unprotect(value));return lease!=null&&lease.UserId==owner&&lease.ExpiresAt>DateTimeOffset.UtcNow&&lease.ExpiresAt<=DateTimeOffset.UtcNow.AddSeconds(31)?lease:null;}catch(Exception e)when(e is CryptographicException or JsonException){return null;}}
}

public sealed class NavigationLeaseFilter:Attribute,IAsyncActionFilter
{
 public async Task OnActionExecutionAsync(ActionExecutingContext c,ActionExecutionDelegate next)
 {
  // History exposes user-owned progress only, never live route instructions.
  if(c.ActionDescriptor.RouteValues["action"]=="JourneyHistory"){await next();return;}
  var owner=c.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)??"";
  var gate=c.HttpContext.RequestServices.GetRequiredService<NavigationBookingGate>();
  var lease=gate.Read(c.HttpContext.Request.Headers["X-Wusool-Navigation-Lease"].ToString(),owner);
  if(lease==null){c.Result=new ObjectResult(new{code="NAVIGATION_LEASE_REQUIRED"}){StatusCode=403};return;}
  var db=c.HttpContext.RequestServices.GetRequiredService<WusoolDbContext>();var ct=c.HttpContext.RequestAborted;
  Guid? branch=null;Guid? booking=null;
  if(c.ActionArguments.TryGetValue("id",out var value)&&value is Guid id){
   if(c.HttpContext.Request.Path.Value!.Contains("indoor-journeys/")){var j=await db.NavigationJourneys.AsNoTracking().Where(j=>j.Id==id&&j.UserId==owner).Select(j=>new{j.BranchId,j.BookingId}).SingleOrDefaultAsync(ct);branch=j?.BranchId;booking=j?.BookingId;}
   else branch=id;
  }else if(c.ActionArguments.TryGetValue("body",out var body)&&body is JsonElement json&&json.TryGetProperty("branchId",out var b)&&b.TryGetGuid(out var bid))branch=bid;
  if(branch!=lease.BranchId||booking!=null&&booking!=lease.BookingId||!await gate.Eligible(lease.BookingId,lease.BranchId,owner,ct)){
   c.Result=new ObjectResult(new{code="QR_CHECKIN_REQUIRED",message="An owned, QR-verified, received booking is required; closed bookings cannot navigate."}){StatusCode=403};return;
  }
  c.HttpContext.Items[typeof(NavigationBookingGate.Lease)]=lease;
  var executed=await next();
  // Long inference and concurrent company closure must not release a stale authorization.
  if(lease.ExpiresAt<=DateTimeOffset.UtcNow||!await gate.Eligible(lease.BookingId,lease.BranchId,owner,ct))executed.Result=new ObjectResult(new{code="NAVIGATION_REVOKED"}){StatusCode=403};
 }
}
