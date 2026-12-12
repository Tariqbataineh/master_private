using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Communication;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.Controllers.Api;
[AllowAnonymous,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AnnouncementsController(WusoolDbContext db):ApiControllerBase
{
 [HttpGet("/api/announcements")]public async Task<IActionResult> List([FromQuery]int page=1,CancellationToken ct=default){if(Request.Query.Any(q=>q.Key!="page"||q.Value.Count!=1)||page is <1 or >100000)return BadRequest();string audience="visitor";
 if(User.Identity?.IsAuthenticated==true){var roles=User.FindAll(ClaimTypes.Role).Select(c=>c.Value).Distinct().ToArray();if(roles.Length!=1||roles[0] is not("Admin" or "Organization" or "User"))return StatusCode(403);audience=roles[0] switch{"User"=>"user","Organization"=>"organization",_=>"admin"};}
 // Same answer for everyone in an audience: cache it until related data changes, at most 30 s so scheduled ones start on time.
 var cache=HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
 var key=("announcements",audience,page,HttpContext.RequestServices.GetRequiredService<Wusool.Infrastructure.Persistence.DataChangeVersion>().Current);
 if(cache.TryGetValue(key,out object? cached)&&cached is not null)return Ok(cached);
 try{var now=DateTimeOffset.UtcNow;
            var q=db.Set<Announcement>().AsNoTracking().Where(a=>a.Enabled&&(a.Audience=="all"||a.Audience==audience)&&(a.StartsAt==null||a.StartsAt<=now)&&(a.EndsAt==null||a.EndsAt>now));
            object result=new{
                total=await q.CountAsync(ct),page,
                items=await q.OrderByDescending(a=>a.CreatedAt).ThenBy(a=>a.Id).Skip((page-1)*100).Take(100).Select(a=>new{
                    a.Id,a.Title,message=a.Body,start=a.StartsAt,end=a.EndsAt}).ToListAsync(ct)};
            cache.Set(key,result,TimeSpan.FromSeconds(30));
            return Ok(result);}
        catch(DbException){
            return Problem(statusCode:503,
                title:"Announcements unavailable; no local records substituted.");}}
}
