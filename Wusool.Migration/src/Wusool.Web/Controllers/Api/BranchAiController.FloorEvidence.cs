using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Catalog;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Communication;
using Wusool.Web.AI;
namespace Wusool.Web.Controllers.Api;
public sealed partial class BranchAiController
{
 [HttpGet("/api/branches/{id:guid}/ai/floor-evidence")]
 public Task<IActionResult> FloorEvidence(Guid id,CancellationToken ct)=>Run(async()=>{await Scope(id,false,ct);return Ok(new{items=await new FloorAccessibilityEvidence(db).Read(id,ct),scoring="Existing approved rubric only; declarations and AI suggestions earn no points."});});
 sealed record ReviewFloorCriterion(bool Available,string Method,string Reason,Guid[] MediaIds);
 [Authorize(Roles="Admin"),HttpPost("/api/branches/{id:guid}/ai/floors/{floor:guid}/criteria/{criterion}/review")]
 public Task<IActionResult> ReviewFloor(Guid id,Guid floor,string criterion,JsonElement body,CancellationToken ct)=>Run(async()=>{
  await Scope(id,true,ct);var input=ManagementController.Input<ReviewFloorCriterion>(body);if(!FloorAccessibilityEvidence.Keys.Contains(criterion)||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000||input.MediaIds.Length>20||input.MediaIds.Distinct().Count()!=input.MediaIds.Length||input.Method is not("physical-inspection" or "administrative-record" or "image-presence")||input.Method=="image-presence"&&(criterion!="stairs"||input.MediaIds.Length==0))return BadRequest();
  var expected=Expected();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var f=await db.Set<BranchFloor>().AsNoTracking().SingleOrDefaultAsync(f=>f.Id==floor&&f.BranchId==id,ct);if(f==null)return NotFound();if(f.Version!=expected)return StatusCode(412);
  var author=await db.Set<AuditEvent>().AsNoTracking().Where(a=>a.Action=="save-floor-declarations"&&a.ResourceId==id.ToString()).OrderByDescending(a=>a.OccurredAt).Select(a=>a.ActorId).FirstOrDefaultAsync(ct);if(author==null||author==Actor)return StatusCode(403,new{code="INDEPENDENT_DECLARATION_REVIEW_REQUIRED"});
  var helper=new FloorAccessibilityEvidence(db);var current=(await helper.Read(id,ct)).SingleOrDefault(r=>r.FloorId==floor&&r.Criterion==criterion);if(current==null||current.Declaration is null or "not-sure")return Conflict(new{code="DECLARATION_UNKNOWN"});if(input.MediaIds.Any(m=>!current.MediaIds.Contains(m)))return BadRequest();foreach(var media in input.MediaIds)await Bytes(await Asset(id,media,ct),ct);
  var key=FloorAccessibilityEvidence.Key(id,floor,criterion);var number=await db.Set<ConfigurationVersion>().Where(r=>r.ResourceType=="floor-accessibility-review"&&r.ResourceKey==key).MaxAsync(r=>(int?)r.Number,ct)??0;
  var decision=new FloorCriterionDecision(floor,f.Version,criterion,current.Declaration,input.Available,input.Method,input.Reason.Trim(),Actor,input.MediaIds,await helper.Fingerprint(id,floor,input.MediaIds,ct));var row=new ConfigurationVersion{ResourceType="floor-accessibility-review",ResourceKey=key,Number=number+1,State="reviewed",AuthorId=Actor,DefinitionJson=JsonSerializer.Serialize(decision,VisionEnvelope.Json)};db.Add(row);Audit("review-floor-criterion",row.Id.ToString(),input.Reason.Trim());await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(new{row.Id,row.Version,criterion,verifiedAvailable=input.Available,method=input.Method,limitation=FloorAccessibilityEvidence.Limitation(criterion)});
 });
}
