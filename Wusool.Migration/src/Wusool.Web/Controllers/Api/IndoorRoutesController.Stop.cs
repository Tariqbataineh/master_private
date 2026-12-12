using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Wusool.Web.Controllers.Api;
public sealed partial class IndoorRoutesController
{
 [HttpPost("/api/users/me/indoor-journeys/{id:guid}/stop")]
 public Task<IActionResult> StopJourney(Guid id,CancellationToken ct)=>JourneyRun(async()=>{
  var row=await db.NavigationJourneys.SingleOrDefaultAsync(j=>j.Id==id&&j.UserId==JourneyOwner,ct);if(row==null)return NotFound();
  var tag=Request.Headers.IfMatch.ToString();if(tag.Length==0)return StatusCode(428);if(tag!='"'+row.Version.ToString("N")+'"')return StatusCode(412);
  if(row.State!="manual-step-free")return Conflict();row.State="user-stopped";row.CompletedAt=DateTimeOffset.UtcNow;await db.SaveChangesAsync(ct);Response.Headers.ETag='"'+row.Version.ToString("N")+'"';return Ok(new{row.Id,row.State,row.Version,bookingClosed=false});
 });
}
