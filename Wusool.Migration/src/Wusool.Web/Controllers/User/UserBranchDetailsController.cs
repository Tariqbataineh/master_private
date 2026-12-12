using System.Data.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Catalog;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.Controllers.User;
using Wusool.Web.Controllers.Api;
[Authorize(Roles="User"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserBranchDetailsController(WusoolDbContext db):Wusool.Web.Controllers.User.UserMvcController
{
 [HttpGet("/api/users/me/branches/{id:guid}/hours"),HttpGet("/user/actions/branches/{id:guid}/hours")]
 public async Task<IActionResult> Hours(Guid id,CancellationToken ct){
  if(Request.Query.Count!=0)return BadRequest(new{code="VALIDATION_ERROR"});
  try{
   var branch=await CatalogReader.Published(db).Where(b=>b.Id==id).Select(b=>new{b.OperatingScheduleId}).SingleOrDefaultAsync(ct);
   if(branch==null)return NotFound(new{code="NOT_FOUND"});
   if(branch.OperatingScheduleId==null)return Ok(new{exists=false});
   // Explicit limited projection: no author identifiers or private change requests.
   var value=await db.Set<OperatingSchedule>().AsNoTracking().AsSplitQuery().Where(s=>s.Id==branch.OperatingScheduleId&&s.BranchId==id).Select(s=>new{exists=true,week=s.Week.OrderBy(w=>w.Day).Select(w=>new{w.Day,w.IsOpen,periods=w.Periods.OrderBy(p=>p.Position).Select(p=>new{p.OpenMinute,p.CloseMinute}).ToList()}).ToList(),specialDays=s.SpecialDays.OrderBy(d=>d.Date).Select(d=>new{d.Date,d.IsClosed,periods=d.Periods.OrderBy(p=>p.Position).Select(p=>new{p.OpenMinute,p.CloseMinute}).ToList()}).ToList(),closures=s.Closures.OrderBy(d=>d.Date).Select(d=>d.Date).ToList()}).SingleOrDefaultAsync(ct);
   if(value==null)return StatusCode(503,new{code="SCHEDULE_UNAVAILABLE"});return Ok(value);
  }catch(Exception e)when(e is DbException or DbUpdateException){return StatusCode(503,new{code="STORAGE_UNAVAILABLE"});}
 }
}
