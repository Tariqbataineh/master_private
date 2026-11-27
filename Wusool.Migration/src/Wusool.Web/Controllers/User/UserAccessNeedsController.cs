using System.Data;
using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Domain.Schema.Profiles;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.Controllers.User;
using Wusool.Web.Controllers.Api;
[Authorize(Roles="User"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserAccessNeedsController(WusoolDbContext db):Wusool.Web.Controllers.User.UserMvcController
{
 string Owner=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity required.");
 async Task<IActionResult> Run(Func<Task<IActionResult>> f){try{if(Request.Query.Count!=0)throw new ResourceFailure(400,"VALIDATION_ERROR","No identity or arbitrary selectors accepted.");return await f();}catch(ResourceFailure e){return StatusCode(e.Status,new{code=e.Code,message=e.Message});}catch(DbUpdateConcurrencyException){return StatusCode(412,new{code="CONFLICT"});}catch(Exception e)when(e is DbException or DbUpdateException){return StatusCode(503,new{code="STORAGE_UNAVAILABLE"});}}
 async Task<object> Read(CancellationToken ct){var value=await db.Set<UserPreferences>().AsNoTracking().Where(x=>x.UserId==Owner&&x.NeedsVersion!=null).Select(x=>new{GuidanceMethod=x.GuidanceMethod!,Version=x.NeedsVersion!.Value}).SingleOrDefaultAsync(ct);var rows=await db.Set<UserAccessNeedSelection>().AsNoTracking().Where(x=>x.UserId==Owner).OrderBy(x=>x.Code).Select(x=>new{x.Kind,x.Code}).ToListAsync(ct);if(value!=null)Response.Headers.ETag='"'+value.Version.ToString("N")+'"';return new{exists=value!=null,version=value?.Version,guidanceMethod=value?.GuidanceMethod??"both",accessibilityNeeds=rows.Where(x=>x.Kind=="need").Select(x=>x.Code),routePreferences=rows.Where(x=>x.Kind=="route").Select(x=>x.Code)};}
 [HttpGet("/api/users/me/access-needs"),HttpGet("/user/actions/access-needs")]
 public Task<IActionResult> Get(CancellationToken ct)=>Run(async()=>Ok(await Read(ct)));
 [HttpPut("/api/users/me/access-needs"),HttpPut("/user/actions/access-needs"),HttpPost("/user/actions/access-needs/save"),RequestSizeLimit(4096)]
 public Task<IActionResult> Put([FromBody] JsonElement body,CancellationToken ct)=>Run(async()=>{
  var input=ManagementController.Input<AccessNeedsInput>(body);
  if(input.AccessibilityNeeds is null||input.RoutePreferences is null||input.GuidanceMethod is not("text" or "voice" or "both")||input.AccessibilityNeeds.Count>6||input.RoutePreferences.Count>6||input.AccessibilityNeeds.Distinct().Count()!=input.AccessibilityNeeds.Count||input.RoutePreferences.Distinct().Count()!=input.RoutePreferences.Count||input.AccessibilityNeeds.Any(v=>!AccessNeedCodes.Needs.Contains(v,StringComparer.Ordinal))||input.RoutePreferences.Any(v=>!AccessNeedCodes.Routes.Contains(v,StringComparer.Ordinal)))throw new ResourceFailure(400,"VALIDATION_ERROR","Unsupported or duplicate preference.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var row=await db.Set<UserPreferences>().SingleOrDefaultAsync(x=>x.UserId==Owner,ct);
  // Access-needs section of the shared UserPreferences row; NeedsVersion null = never saved.
  if(row?.NeedsVersion==null){if(Request.Headers.IfNoneMatch!="*"||Request.Headers.IfMatch.Count>0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Explicit first creation required.");if(row==null){row=new(){UserId=Owner,CreatedAt=DateTimeOffset.UtcNow};db.Add(row);}}else{var tag=Request.Headers.IfMatch.ToString();if(tag.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Reload preferences first.");if(Request.Headers.IfNoneMatch.Count>0||tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var expected))throw new ResourceFailure(400,"VALIDATION_ERROR","Strong ETag required.");if(row.NeedsVersion!=expected)throw new ResourceFailure(412,"CONFLICT","Preferences changed.");}
  row.GuidanceMethod=input.GuidanceMethod;row.NeedsVersion=Guid.NewGuid();row.UpdatedAt=DateTimeOffset.UtcNow;
  db.RemoveRange(await db.Set<UserAccessNeedSelection>().Where(x=>x.UserId==Owner).ToListAsync(ct));await db.SaveChangesAsync(ct);
  foreach(var code in input.AccessibilityNeeds)db.Add(new UserAccessNeedSelection{UserId=Owner,Kind="need",Code=code});foreach(var code in input.RoutePreferences)db.Add(new UserAccessNeedSelection{UserId=Owner,Kind="route",Code=code});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(await Read(ct));
 });
 [HttpGet("/api/users/me/recommendations"),HttpGet("/user/actions/recommendations")]
 public Task<IActionResult> Recommendations(CancellationToken ct)=>Run(async()=>{
  var requested=await db.Set<UserAccessNeedSelection>().AsNoTracking().Where(x=>x.UserId==Owner).OrderBy(x=>x.Code).Select(x=>x.Code).ToListAsync(ct);
  if(requested.Any(code=>!AccessNeedCodes.Features.ContainsKey(code)))throw new ResourceFailure(503,"INVALID_STORED_PREFERENCES","Stored preferences require correction.");
  var published=Wusool.Infrastructure.Catalog.CatalogReader.Published(db);
  var branches=await published.OrderBy(b=>b.Name).Select(b=>new{b.Id,name=b.Name,b.City,category=b.Organization.Type,organizationName=b.Organization.Name,assessmentScore=db.Set<BranchAccessibilityAssessment>().Where(a=>a.BranchId==b.Id&&!a.IsDemo&&a.VerifiedAt!=null&&a.VerifiedById!=null&&a.Score>=0&&a.Score<=100).OrderByDescending(a=>a.VerifiedAt).ThenBy(a=>a.Id).Select(a=>a.Score).FirstOrDefault()}).ToListAsync(ct);
  var ids=published.Select(b=>b.Id);
  var evidence=await db.Set<BranchFacility>().AsNoTracking().Where(f=>ids.Contains(f.BranchId)&&f.VerifiedAt!=null&&f.VerifiedById!=null).Select(f=>new{f.BranchId,code=db.Set<AccessibilityFeature>().Where(a=>a.Id==f.FeatureId).Select(a=>a.Code).Single(),f.Available}).ToListAsync(ct);
  var byBranch=evidence.ToLookup(x=>x.BranchId);var items=branches.Select(b=>{var features=byBranch[b.Id].ToDictionary(x=>x.code,x=>x.Available,StringComparer.Ordinal);var requirements=requested.Select(code=>new{code,status=AccessNeedCodes.Status(AccessNeedCodes.Features[code].Select(f=>features.GetValueOrDefault(f)))}).ToArray();var unknown=requirements.Count(x=>x.status=="unknown");return new{b.Id,b.name,b.City,b.category,b.organizationName,b.assessmentScore,requirements,matched=requirements.Count(x=>x.status=="available"),unknown,matchPercentage=requested.Count==0||unknown>0?(int?)null:(int)Math.Round(100d*requirements.Count(x=>x.status=="available")/requested.Count)};}).OrderByDescending(x=>x.matched).ThenBy(x=>x.name).ToArray();return Ok(new{items,meaning="Verified selected-feature matching only; not a medical suitability score, accessibility certification, verified indoor route or AI confidence.",preferencesExist=await db.Set<UserPreferences>().AnyAsync(x=>x.UserId==Owner&&x.NeedsVersion!=null,ct)});
 });
}
