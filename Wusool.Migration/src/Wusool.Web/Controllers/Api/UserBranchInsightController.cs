using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.AI;
namespace Wusool.Web.Controllers.Api;

/// <summary>
/// "Accessibility & AI Analysis" for visitors: a local-AI reading of a published branch's public photos (the branch's own,
/// else the organization's building photo) plus organization-reported features.
/// Fast path: a result is stored per branch, language and exact photo set (memory, then the database), so it is shown
/// at once to every visitor and survives restarts; the AI only runs again when the photos change or a visitor asks to refresh.
/// Visitors asking for the same branch at the same time share one AI run.
/// </summary>
[Authorize(Roles="User"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserBranchInsightController(WusoolDbContext db,IProfileFileStore files,IWusoolBranchInsight insight,IMemoryCache cache):ControllerBase
{
 const string Public="catalog-image-public";
 const string StoredState="visitor-insight";
 static readonly JsonSerializerOptions StoredJson=new(JsonSerializerDefaults.Web);
 static readonly ConcurrentDictionary<string,Task<BranchInsight>> Running=new();
 static ObjectResult Problem(int status,string code,string message)=>new(new{code,message}){StatusCode=status};

 sealed record Stored(int? Score,string Summary,IReadOnlyList<InsightFeature> Features,IReadOnlyList<string> Strengths,IReadOnlyList<string> Concerns,IReadOnlyList<string> Tips,
  int Photos,string PhotoSource,IReadOnlyList<Guid> PhotoIds,DateTimeOffset AnalyzedAt,string Language);

 static object View(Stored s)=>new{s.Score,s.Summary,s.Features,s.Strengths,s.Concerns,s.Tips,
  photos=s.Photos,photoSource=s.PhotoSource,photoItems=s.PhotoIds.Select(u=>new{id=u,url="/api/catalog-images/public/"+u}).ToArray(),analyzedAt=s.AnalyzedAt,model="Python (local)",
  disclaimer=s.Language=="ar"?"تقدير بالذكاء الاصطناعي من الصور المنشورة فقط، وليس تدقيقًا ميدانيًا أو شهادة.":"AI estimate from published photos only — not an on-site audit or certification."};

 [HttpGet("/api/users/me/branches/{id:guid}/ai-insight")]
 [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("ai-vision")]
 public async Task<IActionResult> Get(Guid id,[FromQuery]string? lang,[FromQuery]bool refresh=false,CancellationToken ct=default)
 {
  try
  {
   var language=lang=="ar"?"ar":"en";
   var branch=await db.Set<Branch>().AsNoTracking()
    .Where(b=>b.Id==id&&!b.IsDeleted&&b.Active&&b.IsPublished&&!b.Organization.IsDeleted&&b.Organization.Status=="active"&&b.Organization.ApprovalStatus=="approved")
    .Select(b=>new{b.Id,b.Name,b.City,b.Address,b.OrganizationId,Org=b.Organization.Name}).SingleOrDefaultAsync(ct);
   if(branch is null)return NotFound();
   var media=await db.MediaAssets.AsNoTracking().Where(m=>m.AvailabilityState==Public&&m.CatalogBranchId==id&&m.StorageKey!=null).OrderBy(m=>m.CreatedAt).Take(PythonBranchInsight.MaxPhotos).ToListAsync(ct);
   var source="branch";
   if(media.Count==0){media=await db.MediaAssets.AsNoTracking().Where(m=>m.AvailabilityState==Public&&m.CatalogOrganizationId==branch.OrganizationId&&m.CatalogBranchId==null&&m.CatalogTicketServiceId==null&&m.CatalogServiceId==null&&m.StorageKey!=null).OrderBy(m=>m.CreatedAt).Take(PythonBranchInsight.MaxPhotos).ToListAsync(ct);source="organization";}
   if(media.Count==0)return Problem(404,"NO_PHOTOS","This branch has no published photos to analyze yet.");

   // One key per branch + language + exact photo set: new or replaced photos give a new analysis automatically.
   var key=$"ai-insight:{id}:{language}:{string.Join(',',media.Select(m=>m.Id+"/"+Convert.ToHexString(m.ContentHash??[])))}";
   var reference=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
   if(!refresh)
   {
    if(cache.TryGetValue(key,out Stored? hot)&&hot is not null)return Ok(View(hot));
    var json=await db.Set<AiAnalysisJob>().AsNoTracking().Where(j=>j.BranchId==id&&j.State==StoredState&&j.ProviderReference==reference&&j.ResultJson!=null)
     .OrderByDescending(j=>j.CompletedAt).Select(j=>j.ResultJson).FirstOrDefaultAsync(ct);
    if(json is not null)
    {
     try{var saved=JsonSerializer.Deserialize<Stored>(json,StoredJson);if(saved is not null){cache.Set(key,saved,TimeSpan.FromHours(12));return Ok(View(saved));}}
     catch(JsonException){/* unreadable old row: analyze again */}
    }
   }

   var photos=new List<byte[]>();var used=new List<Guid>();
   foreach(var m in media)
   {
    if(m.ContentHash is null||m.ContentType is null||m.OriginalName is null)continue;
    var bytes=await files.ReadAsync(m.StorageKey!,ct);
    if(bytes.LongLength!=m.Length||!CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes),m.ContentHash))continue;
    try{VisionImages.Validate(m.OriginalName,m.ContentType,bytes);}catch(ResourceFailure){continue;}
    photos.Add(bytes);used.Add(m.Id);
   }
   if(photos.Count==0)return Problem(503,"PHOTOS_UNAVAILABLE","The published photos could not be read for analysis.");
   var reported=await db.Set<BranchFacility>().AsNoTracking().Where(f=>f.BranchId==id)
    .Select(f=>new{Code=db.Set<AccessibilityFeature>().Where(a=>a.Id==f.FeatureId).Select(a=>a.Code).FirstOrDefault(),f.Available,Verified=f.VerifiedAt!=null}).ToListAsync(ct);
   var context=string.Join("\n",new[]{
    $"Organization: {branch.Org}",$"Branch: {branch.Name} — {branch.Address}, {branch.City}",
    $"Photos supplied: {photos.Count} ({(source=="branch"?"this branch":"the organization's building")})",
    reported.Count==0?"Reported accessibility features: none reported":
     "Reported accessibility features: "+string.Join(", ",reported.Select(r=>$"{r.Code}={(r.Available==true?"yes":r.Available==false?"no":"unknown")}{(r.Verified?" (verified)":"")}"))});

   // Share one AI run between visitors asking for the same branch at once. The run is not tied to the first
   // visitor's connection, so if they leave the page the answer is still saved for everyone else.
   var mine=false;
   var run=Running.GetOrAdd(key,_=>{mine=true;return insight.Analyze(photos,context,language,CancellationToken.None);});
   BranchInsight result;
   try{result=await run.WaitAsync(ct);}
   finally{if(mine)_=run.ContinueWith(_=>Running.TryRemove(new KeyValuePair<string,Task<BranchInsight>>(key,run)),TaskScheduler.Default);}

   var stored=new Stored(result.Score,result.Summary,result.Features,result.Strengths,result.Concerns,result.Tips,photos.Count,source,used,DateTimeOffset.UtcNow,language);
   cache.Set(key,stored,TimeSpan.FromHours(12));
   if(mine)
   {
    var now=stored.AnalyzedAt;
    var actor=User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value??"";
    db.Add(new AiAnalysisJob{BranchId=id,UserId=actor,State=StoredState,ProviderReference=reference,ResultJson=JsonSerializer.Serialize(stored,StoredJson),CompletedAt=now,CreatedAt=now,UpdatedAt=now});
    db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor,Action="branch-ai-insight",ResourceType="branch",ResourceId=id.ToString(),OccurredAt=now});
    await db.SaveChangesAsync(ct);
   }
   return Ok(View(stored));
  }
  catch(OperationCanceledException) when (ct.IsCancellationRequested)
  {
   // Ending this request does not cancel the analysis shared with other visitors.
   return StatusCode(StatusCodes.Status499ClientClosedRequest);
  }
  catch(ResourceFailure e){return Problem(e.Status,e.Code,e.Message);}
 }
}
