using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Navigation;
using Wusool.Web.AI;
namespace Wusool.Web.Controllers.Api;
public sealed partial class BranchAiController
{
 sealed record AssessmentReview(string Reason);
 public sealed record AssessmentSnapshot(ReadinessReport Report,Guid[] AnalysisIds,string Boundary);
 [HttpGet("/api/branches/{id:guid}/ai/assessments")]
 public Task<IActionResult> Assessments(Guid id,CancellationToken ct)=>Run(async()=>{await Scope(id,false,ct);return Ok(new{items=await db.Set<ConfigurationVersion>().AsNoTracking().Where(r=>r.ResourceType=="branch-ai-assessment"&&r.ResourceKey==id.ToString()).OrderByDescending(r=>r.Number).Take(30).Select(r=>new{r.Id,r.Version,r.State,r.Number,r.DefinitionJson,r.PublishedAt}).ToListAsync(ct)});});
 // This uses the one existing rubric. Observations do not become measurements or verified facilities.
 [HttpPost("/api/branches/{id:guid}/ai/assessment")]
 public Task<IActionResult> Assess(Guid id,CancellationToken ct)=>Run(async()=>{
  await Scope(id,true,ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var report=await readiness.Calculate(id,ct);
  var jobs=await db.Set<AiAnalysisJob>().AsNoTracking().Where(j=>j.BranchId==id&&j.ResultJson!=null&&(j.State=="vision-reviewed"||j.State=="vision-unreviewed")).OrderBy(j=>j.Id).Select(j=>j.Id).ToArrayAsync(ct);
  var snapshot=new AssessmentSnapshot(report,jobs,"Provisional existing-rubric score only. AI suggestions are not facility verification, measurements or floor labels. Unsupported criteria remain unknown.");
  var q=db.Set<ConfigurationVersion>().Where(c=>c.ResourceType=="branch-ai-assessment"&&c.ResourceKey==id.ToString());var old=await q.OrderByDescending(c=>c.Number).FirstOrDefaultAsync(ct);
  var row=new ConfigurationVersion{ResourceType="branch-ai-assessment",ResourceKey=id.ToString(),Number=(old?.Number??0)+1,State="provisional",AuthorId=Actor,DefinitionJson=JsonSerializer.Serialize(snapshot,VisionEnvelope.Json)};db.Add(row);Audit("provisional-readiness-assessment",row.Id.ToString());await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);Response.Headers.ETag='"'+row.Version.ToString("N")+'"';return Ok(new{row.Id,row.Version,row.State,snapshot});
 });
 [Authorize(Roles="Admin"),HttpPost("/api/branches/{id:guid}/ai/assessment/{assessment:guid}/publish")]
 public Task<IActionResult> PublishAssessment(Guid id,Guid assessment,JsonElement body,CancellationToken ct)=>Run(async()=>{
  await Scope(id,true,ct);var input=ManagementController.Input<AssessmentReview>(body);if(string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)return BadRequest();var expected=Expected();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var current=await readiness.Calculate(id,ct);
  var row=await db.Set<ConfigurationVersion>().SingleOrDefaultAsync(c=>c.Id==assessment&&c.ResourceType=="branch-ai-assessment"&&c.ResourceKey==id.ToString(),ct);if(row==null)return NotFound();if(row.Version!=expected)return StatusCode(412);if(row.AuthorId==Actor)return StatusCode(403,new{code="INDEPENDENT_REVIEW_REQUIRED"});var snapshot=JsonSerializer.Deserialize<AssessmentSnapshot>(row.DefinitionJson,VisionEnvelope.Json);
  var floors=await new FloorAccessibilityEvidence(db).Read(id,ct);if(floors.Length>0&&floors.Any(f=>f.State!="verified-by-adequate-evidence"))return Conflict(new{code="FLOOR_EVIDENCE_INSUFFICIENT"});
  if(row.State!="provisional"||snapshot?.Report.Score==null||snapshot.Report.Fingerprint!=current.Fingerprint||current.Criteria.Any(c=>c.Status=="unknown"))return Conflict(new{code="CURRENT_VERIFIED_EVIDENCE_REQUIRED",message="No publication with stale or unknown rubric evidence."});
  if(await db.Set<AiAnalysisJob>().CountAsync(j=>snapshot.AnalysisIds.Contains(j.Id)&&j.BranchId==id&&j.State=="vision-reviewed",ct)!=snapshot.AnalysisIds.Length)return Conflict(new{code="INDEPENDENT_AI_REVIEW_REQUIRED"});
  row.State="published";row.PublishedAt=DateTimeOffset.UtcNow;Audit("publish-readiness-assessment",row.Id.ToString(),input.Reason.Trim());await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(new{row.Id,row.Version,row.State,score=current.Score,meaning=current.Meaning});
 });
}
