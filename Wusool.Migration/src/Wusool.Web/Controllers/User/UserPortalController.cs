using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;

namespace Wusool.Web.Controllers.User;
using Wusool.Web.Controllers.Api;

[Authorize(Roles="User"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserPortalController(IUserPortal service):Wusool.Web.Controllers.User.UserMvcController
{
 string Owner=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity is required.");
 async Task<IActionResult> Run(Func<Task<object>> action,params string[] query)
 {
  try{if(Request.Query.Any(q=>!query.Contains(q.Key,StringComparer.Ordinal)||q.Value.Count!=1))throw new ResourceFailure(400,"VALIDATION_ERROR","Unsupported selector.");return Ok(await action());}
  catch(ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}
  catch(DbUpdateConcurrencyException){return Failure(412,"CONFLICT","Resource changed; reload before retrying.");}
  catch(Exception e)when(e is DbException or DbUpdateException or IOException or UnauthorizedAccessException){return Failure(503,"STORAGE_UNAVAILABLE","Storage is unavailable; do not treat an unconfirmed operation as success.");}
 }
 IActionResult Failure(int status,string code,string detail){var p=new ProblemDetails{Status=status,Title="User Portal operation failed.",Detail=detail};p.Extensions["code"]=code;return StatusCode(status,p);}
 Guid Expected(){var t=Request.Headers.IfMatch.ToString();if(t.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Load the resource first.");if(t.Length!=34||t[0]!='"'||t[^1]!='"'||!Guid.TryParseExact(t[1..^1],"N",out var id))throw new ResourceFailure(400,"VALIDATION_ERROR","One strong ETag is required.");return id;}
 void NoBody(){if(Request.ContentLength is >0||Request.Headers.ContainsKey("Transfer-Encoding"))throw new ResourceFailure(400,"VALIDATION_ERROR","No submitted owner or command body is accepted.");}
 [HttpGet("/api/users/me/portal/catalog"),HttpGet("/user/actions/portal/catalog")]public Task<IActionResult> Catalog(CancellationToken ct)=>Run(async()=>{
  // The published catalog is the same for every signed-in visitor: cache it until related data changes (max 2 minutes).
  var cache=HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
  var key=("portal-catalog",HttpContext.RequestServices.GetRequiredService<Wusool.Infrastructure.Persistence.DataChangeVersion>().Current);
  if(cache.TryGetValue(key,out PortalCatalog? hit)&&hit is not null)return hit;
  var fresh=await service.CatalogAsync(ct);
  cache.Set(key,fresh,new Microsoft.Extensions.Caching.Memory.MemoryCacheEntryOptions{AbsoluteExpirationRelativeToNow=TimeSpan.FromMinutes(2),Size=null});
  return fresh;});
 [HttpGet("/api/users/me/portal/favorites"),HttpGet("/user/actions/portal/favorites")]public Task<IActionResult> Favorites(CancellationToken ct)=>Run(async()=>new{items=await service.FavoritesAsync(Owner,ct)});
 [HttpPut("/api/users/me/portal/favorites/{kind}/{id:guid}"),HttpPut("/user/actions/portal/favorites/{kind}/{id:guid}"),HttpPost("/user/actions/portal/favorites/{kind}/{id:guid}/save")]public Task<IActionResult> Save(string kind,Guid id,CancellationToken ct)=>Favorite(kind,id,true,ct);
 [HttpDelete("/api/users/me/portal/favorites/{kind}/{id:guid}"),HttpDelete("/user/actions/portal/favorites/{kind}/{id:guid}"),HttpPost("/user/actions/portal/favorites/{kind}/{id:guid}/delete")]public Task<IActionResult> Unsave(string kind,Guid id,CancellationToken ct)=>Favorite(kind,id,false,ct);
 Task<IActionResult> Favorite(string kind,Guid id,bool save,CancellationToken ct)=>Run(async()=>{NoBody();await service.SetFavoriteAsync(Owner,kind,id,save,ct);return new{items=await service.FavoritesAsync(Owner,ct)};});
 [HttpGet("/api/users/me/reviews"),HttpGet("/user/actions/reviews")]public Task<IActionResult> MyReviews([FromQuery]int page=1,[FromQuery]int pageSize=100,CancellationToken ct=default)=>Run(()=>service.ReviewsAsync(Owner,true,ct,page,pageSize),"page","pageSize");
 [HttpGet("/api/users/me/community-reviews"),HttpGet("/user/actions/community-reviews")]public Task<IActionResult> Community([FromQuery]int page=1,[FromQuery]int pageSize=100,CancellationToken ct=default)=>Run(()=>service.ReviewsAsync(Owner,false,ct,page,pageSize),"page","pageSize");
 [HttpPost("/api/users/me/reviews"),HttpPost("/user/actions/reviews"),RequestSizeLimit(16384)]public Task<IActionResult> CreateReview([FromBody] JsonElement body,CancellationToken ct)=>Run(()=>service.SaveReviewAsync(Owner,null,null,ManagementController.Input<ReviewInput>(body),ct));
 [HttpPatch("/api/users/me/reviews/{id:guid}"),HttpPatch("/user/actions/reviews/{id:guid}"),HttpPost("/user/actions/reviews/{id:guid}/edit"),RequestSizeLimit(16384)]public Task<IActionResult> EditReview(Guid id,[FromBody] JsonElement body,CancellationToken ct)=>Run(()=>service.SaveReviewAsync(Owner,id,Expected(),ManagementController.Input<ReviewInput>(body),ct));
 [HttpDelete("/api/users/me/reviews/{id:guid}"),HttpDelete("/user/actions/reviews/{id:guid}"),HttpPost("/user/actions/reviews/{id:guid}/delete")]public Task<IActionResult> DeleteReview(Guid id,CancellationToken ct)=>Run(async()=>{NoBody();await service.DeleteReviewAsync(Owner,id,Expected(),ct);return new{deleted=true};});
 [HttpGet("/api/users/me/accessibility-reports"),HttpGet("/user/actions/accessibility-reports")]public Task<IActionResult> Reports([FromQuery]int page=1,[FromQuery]int pageSize=100,CancellationToken ct=default)=>Run(()=>service.ReportsAsync(Owner,ct,page,pageSize),"page","pageSize");
 [HttpPost("/api/users/me/accessibility-reports"),HttpPost("/user/actions/accessibility-reports"),RequestSizeLimit(32768)]public Task<IActionResult> Report([FromBody] JsonElement body,CancellationToken ct)=>Run(()=>service.CreateReportAsync(Owner,ManagementController.Input<ReportInput>(body),ct));
 [HttpPatch("/api/users/me/accessibility-reports/{id:guid}"),HttpPatch("/user/actions/accessibility-reports/{id:guid}"),HttpPost("/user/actions/accessibility-reports/{id:guid}/edit"),RequestSizeLimit(32768)]public Task<IActionResult> EditReport(Guid id,[FromBody] JsonElement body,CancellationToken ct)=>Run(()=>service.EditReportAsync(Owner,id,Expected(),ManagementController.Input<ReportInput>(body),ct));
 [HttpDelete("/api/users/me/accessibility-reports/{id:guid}"),HttpDelete("/user/actions/accessibility-reports/{id:guid}"),HttpPost("/user/actions/accessibility-reports/{id:guid}/delete")]public Task<IActionResult> DeleteReport(Guid id,CancellationToken ct)=>Run(async()=>{NoBody();await service.DeleteReportAsync(Owner,id,Expected(),ct);return new{deleted=true};});
 [HttpPost("/api/users/me/place-submissions"),HttpPost("/user/actions/place-submissions"),RequestSizeLimit(32768)]public Task<IActionResult> Place([FromBody] JsonElement body,CancellationToken ct)=>Run(()=>service.SubmitPlaceAsync(Owner,ManagementController.Input<PlaceInput>(body),ct));
 [HttpGet("/api/users/me/jobs"),HttpGet("/user/actions/jobs")]public Task<IActionResult> Jobs([FromQuery]int page=1,[FromQuery]int pageSize=100,CancellationToken ct=default)=>Run(()=>service.JobsAsync(ct,page,pageSize),"page","pageSize");
 [HttpGet("/api/users/me/job-applications"),HttpGet("/user/actions/job-applications")]public Task<IActionResult> Applications([FromQuery]int page=1,[FromQuery]int pageSize=100,CancellationToken ct=default)=>Run(()=>service.ApplicationsAsync(Owner,ct,page,pageSize),"page","pageSize");
 [HttpGet("/api/users/me/recruitment/{kind}"),HttpGet("/user/actions/recruitment/{kind}")]public Task<IActionResult> Recruitment(string kind,CancellationToken ct)=>Run(()=>service.RecruitmentRecordsAsync(Owner,kind,ct));
 private sealed record RecruitmentInput(string Action,IReadOnlyList<JobAnswerInput>? Answers);
 [HttpPost("/api/users/me/recruitment/{kind}/{id:guid}/actions"),HttpPost("/user/actions/recruitment/{kind}/{id:guid}/actions"),RequestSizeLimit(262144)]public Task<IActionResult> RecruitmentAction(string kind,Guid id,[FromBody] JsonElement body,CancellationToken ct)=>Run(()=>{var v=ManagementController.Input<RecruitmentInput>(body);return service.RecruitmentActionAsync(Owner,kind,id,Expected(),v.Action,v.Answers,ct);});
 [HttpPost("/api/users/me/jobs/{id:guid}/applications"),HttpPost("/user/actions/jobs/{id:guid}/applications"),RequestSizeLimit(262144)]public Task<IActionResult> Apply(Guid id,[FromBody] JsonElement body,CancellationToken ct)=>Run(()=>service.ApplyAsync(Owner,id,ManagementController.Input<JobApplyInput>(body),ct));
}
