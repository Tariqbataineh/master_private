using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Bookings;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.AI;
namespace Wusool.Web.Controllers;
[Authorize(Roles="User"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class NavigationAuthorizationController(WusoolDbContext db,NavigationBookingGate gate):Controller
{
 [HttpGet("/api/users/me/navigation/bookings")]
 public async Task<IActionResult> Bookings(CancellationToken ct){if(Request.Query.Count!=0)return BadRequest();var owner=User.FindFirstValue(ClaimTypes.NameIdentifier)!;return Ok(new{items=await db.Set<Booking>().AsNoTracking().Where(b=>b.UserId==owner&&!b.IsDeleted&&!b.ScheduleBlocked&&!b.ScheduleConflict&&b.Status=="in-progress"&&b.JourneyState=="serving"&&b.VerifiedById!=null&&b.VerifiedAt!=null&&b.PassUsedAt!=null&&b.ReceivedAt!=null&&b.CompletedAt==null&&b.CancelledAt==null).OrderByDescending(b=>b.ReceivedAt).Take(100).Select(b=>new{b.Id,b.BranchId,b.BranchName,b.Reference}).ToListAsync(ct)});}
 [HttpPost("/user/actions/navigation/lease"),HttpPost("/api/users/me/navigation/lease"),ValidateAntiForgeryToken]
 public async Task<IActionResult> Lease([FromBody]System.Text.Json.JsonElement body,CancellationToken ct){
  if(body.ValueKind!=System.Text.Json.JsonValueKind.Object||body.EnumerateObject().Count()!=1||!body.TryGetProperty("bookingId",out var id)||!id.TryGetGuid(out var booking)||Request.Query.Count!=0)return BadRequest();
  var owner=User.FindFirstValue(ClaimTypes.NameIdentifier)!;var branch=await db.Set<Booking>().AsNoTracking().Where(b=>b.Id==booking&&b.UserId==owner).Select(b=>(Guid?)b.BranchId).SingleOrDefaultAsync(ct);
  if(branch==null||!await gate.Eligible(booking,branch.Value,owner,ct))return StatusCode(403,new{code="QR_CHECKIN_REQUIRED"});
  var lease=new NavigationBookingGate.Lease(booking,branch.Value,owner,DateTimeOffset.UtcNow.AddSeconds(30));return Ok(new{lease=gate.Issue(lease),lease.BookingId,lease.BranchId,lease.ExpiresAt});
 }
}
