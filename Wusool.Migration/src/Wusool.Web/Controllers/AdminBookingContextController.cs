using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Bookings;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.Controllers;
[Authorize(Roles="Admin"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AdminBookingContextController(WusoolDbContext db,TimeProvider clock):Controller
{
 [HttpGet("/admin/actions/bookings/reception-context")]
 public async Task<IActionResult> Reception([FromQuery] Guid[] ids,CancellationToken ct){var owner=User.FindFirstValue(ClaimTypes.NameIdentifier);if(string.IsNullOrEmpty(owner))return Unauthorized();if(!ModelState.IsValid||ids.Length is <1 or >100||ids.Any(id=>id==Guid.Empty)||ids.Distinct().Count()!=ids.Length)return BadRequest();var now=clock.GetUtcNow();return Ok(new{items=await db.Set<Booking>().AsNoTracking().Where(b=>ids.Contains(b.Id)&&!b.IsDeleted&&((b.VerifiedById==owner&&b.VerifiedAt!=null&&b.PassUsedAt==null)||((b.Status=="confirmed"||b.Status=="in-progress")&&b.JourneyState!="arrived"&&b.JourneyState!="serving"&&b.JourneyState!="completed"&&b.StartsAt.AddMinutes(30)<=now))).Select(b=>new{b.Id,qrVerified=b.VerifiedById==owner&&b.VerifiedAt!=null&&b.PassUsedAt==null?new{actorId=owner,at=b.VerifiedAt}:null,timing=new{canNoShow=(b.Status=="confirmed"||b.Status=="in-progress")&&b.JourneyState!="arrived"&&b.JourneyState!="serving"&&b.JourneyState!="completed"&&b.StartsAt.AddMinutes(30)<=now,late=b.StartsAt<now}}).ToListAsync(ct)});}
}
