using System.Data.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Application.Catalog;
namespace Wusool.Web.Controllers;
[AllowAnonymous,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class PublicDiscoveryController(IPublicDiscovery service):Controller
{
 async Task<IActionResult> Read(Func<Task<object>> read,string[] keys){try{if(Request.Query.Any(q=>!keys.Contains(q.Key)||q.Value.Count!=1)||!ModelState.IsValid)return BadRequest();return Ok(await read());}catch(ResourceFailure e){return Problem(statusCode:e.Status,title:e.Message);}catch(DbException){return Problem(statusCode:503,title:"Public data is unavailable; no local fallback.");}}
 [HttpGet("/visitor/actions/places")]public Task<IActionResult> Places(string? search=null,int page=1,CancellationToken ct=default,Guid? id=null)=>Read(async()=>await service.PlacesAsync(search,page,ct,id),["search","page","id"]);
 [HttpGet("/visitor/actions/places/{id:guid}/hours")]public Task<IActionResult> Hours(Guid id,CancellationToken ct)=>Read(()=>service.HoursAsync(id,ct),[]);
 [HttpGet("/visitor/actions/reviews")]public Task<IActionResult> Reviews(Guid? branch=null,int page=1,CancellationToken ct=default)=>Read(async()=>await service.ReviewsAsync(branch,page,ct),["branch","page"]);
 [HttpGet("/visitor/actions/continue")]public IActionResult Continue(string kind,Guid? id=null){if(!ModelState.IsValid||Request.Query.Any(q=>q.Key is not("kind" or "id")||q.Value.Count!=1)||id==Guid.Empty)return BadRequest();var destination=kind switch{"booking"=>"/user/html/plan-visit.html"+(id==null?"":"?id="+id.Value.ToString("D")),"jobs"=>"/user/html/recruitment.html?view=vacancies","support"=>"/user/html/help-support.html",_=>null};if(destination==null)return BadRequest();if(User.Identity?.IsAuthenticated!=true)return Redirect("/visitor/html/login.html?returnTo="+Uri.EscapeDataString(destination));if(!User.IsInRole("User"))return StatusCode(403);return Redirect(destination);}
 [HttpGet("/visitor/actions/jobs")]public Task<IActionResult> Jobs(int page=1,CancellationToken ct=default)=>Read(()=>service.JobsAsync(page,ct),["page"]);
}
