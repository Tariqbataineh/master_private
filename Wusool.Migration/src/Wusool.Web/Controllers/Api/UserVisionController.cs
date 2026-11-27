using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Catalog;
using Wusool.Web.AI;
using Wusool.Application.Catalog;
namespace Wusool.Web.Controllers.Api;
[Authorize(Roles="User"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserVisionController(WusoolDbContext db,IWusoolVision vision,BranchReadiness readiness):ApiControllerBase
{
 async Task<bool> Public(Guid id,CancellationToken ct)=>await db.Set<Branch>().AsNoTracking().AnyAsync(b=>b.Id==id&&!b.IsDeleted&&b.Active&&b.IsPublished&&!b.Organization.IsDeleted&&b.Organization.Status=="active"&&b.Organization.ApprovalStatus=="approved",ct);
 [HttpGet("/api/users/me/branches/{id:guid}/readiness")]
 public async Task<IActionResult> Readiness(Guid id,CancellationToken ct){await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);if(!await Public(id,ct))return NotFound();var current=await readiness.Calculate(id,ct);var rows=await db.Set<Wusool.Domain.Schema.Administration.ConfigurationVersion>().AsNoTracking().Where(r=>r.ResourceType=="branch-ai-assessment"&&r.ResourceKey==id.ToString()&&r.State=="published").OrderByDescending(r=>r.Number).Select(r=>r.DefinitionJson).ToListAsync(ct);var approved=rows.Select(r=>System.Text.Json.JsonSerializer.Deserialize<BranchAiController.AssessmentSnapshot>(r,VisionEnvelope.Json)).FirstOrDefault(r=>r?.Report.Fingerprint==current.Fingerprint);return Ok(approved?.Report??new ReadinessReport(id,"unpublished",null,0,[],[],"No independently approved current-rubric assessment is published; provisional or stale scores are not public."));}
 [HttpPost("/api/users/me/branches/{id:guid}/vision"),RequestSizeLimit(9*1024*1024)]
 [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("ai-vision")]
 public async Task<IActionResult> Observe(Guid id,CancellationToken ct){try{if(!await Public(id,ct))return NotFound();if(!Request.HasFormContentType||Request.Query.Count!=0)return BadRequest();var form=await Request.ReadFormAsync(ct);if(form.Keys.Count!=0||form.Files.Count!=1||form.Files[0].Name!="file")return BadRequest();var file=form.Files[0];if(file.Length is <1 or >8*1024*1024)return StatusCode(413);using var ms=new MemoryStream();await file.CopyToAsync(ms,ct);var bytes=ms.ToArray();VisionImages.Validate(file.FileName,file.ContentType,bytes);var result=await vision.Analyze(new[]{bytes},ct);return Ok(new{model=OllamaVision.Model,result,reviewed=false,navigationResolved=false,location=(object?)null,message="Visual observations only. Select/confirm a real authored landmark; no walking direction or location is inferred from this image."});}catch(ResourceFailure e){return StatusCode(e.Status,new{code=e.Code,message=e.Message});}}
}
