using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Reviews;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.Controllers.User;
using Wusool.Web.Controllers.Api;
[Authorize(Roles="User"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserPlaceSubmissionsController(WusoolDbContext db):Wusool.Web.Controllers.User.UserMvcController
{
 [HttpGet("/api/users/me/place-submissions"),HttpGet("/user/actions/place-submissions")]
 public async Task<IActionResult> List(CancellationToken ct){if(Request.Query.Count>0)return BadRequest(new{code="VALIDATION_ERROR"});var owner=User.FindFirstValue(ClaimTypes.NameIdentifier);if(owner==null)return Unauthorized();try{return Ok(new{items=await db.Set<PlaceSubmission>().AsNoTracking().Where(p=>p.UserId==owner).OrderByDescending(p=>p.CreatedAt).Take(100).Select(p=>new{p.Id,p.Name,p.PlaceType,p.AccessibilityNotes,p.Description,p.City,p.Address,p.State,p.CreatedAt,p.Version}).ToListAsync(ct)});}catch(Exception e)when(e is System.Data.Common.DbException or DbUpdateException){return StatusCode(503,new{code="STORAGE_UNAVAILABLE"});}}
}
