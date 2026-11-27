using System.Data;
using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Navigation;
namespace Wusool.Web.Controllers.Api;

public sealed partial class IndoorRoutesController
{
 private sealed record StartJourney(Guid BranchId,Guid From,Guid To);
 private sealed record ConfirmStep(int Position,bool Confirmed);
 string JourneyOwner=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity required.");
 [HttpGet("/api/users/me/indoor-journeys")]
 public Task<IActionResult> JourneyHistory(CancellationToken ct)=>JourneyRun(async()=>{
  var owned=db.NavigationJourneys.AsNoTracking().Where(j=>j.UserId==JourneyOwner);
  var totals=await owned.GroupBy(j=>1).Select(g=>new{total=g.Count(),completedTotal=g.Count(j=>j.State=="user-reported-complete")}).SingleOrDefaultAsync(ct);
  var items=await owned.OrderByDescending(j=>j.StartedAt).ThenBy(j=>j.Id).Take(100).Select(j=>new{j.Id,j.BookingId,j.State,j.StartedAt,j.CompletedAt,branchName=db.Set<Branch>().Where(b=>b.Id==j.BranchId).Select(b=>b.Name).Single(),aiVerified=false}).ToListAsync(ct);
  return Ok(new{total=totals?.total??0,completedTotal=totals?.completedTotal??0,items,meaning="Completed means user-reported manual progress; not automatic localization or verified safe passage."});
 });
 async Task<IActionResult> JourneyRun(Func<Task<IActionResult>> action){try{if(Request.Query.Count!=0)throw new ResourceFailure(400,"VALIDATION_ERROR","No query selectors accepted.");return await action();}catch(ResourceFailure e){return StatusCode(e.Status,new{code=e.Code,message=e.Message});}catch(DbUpdateConcurrencyException){return StatusCode(412,new{code="CONFLICT"});}catch(Exception e)when(e is DbException or DbUpdateException){return StatusCode(503,new{code="STORAGE_UNAVAILABLE"});}}
 [HttpPost("/api/users/me/indoor-journeys"),RequestSizeLimit(4096)]
 public Task<IActionResult> StartJourneySession(JsonElement body,CancellationToken ct)=>JourneyRun(async()=>{
  var input=ManagementController.Input<StartJourney>(body);
  // Reuse the existing authored-route and identity-bound start-proof gate unchanged.
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var result=await Route(input.BranchId,input.From,input.To,true,ct);
  if(result is not OkObjectResult ok)return result;
  var route=JsonSerializer.SerializeToElement(ok.Value,new JsonSerializerOptions(JsonSerializerDefaults.Web));
  var steps=route.GetProperty("steps").EnumerateArray().ToArray();
  if(steps.Length==0)return Conflict(new{code="ALREADY_AT_DESTINATION",message="No journey is needed for the same start and destination."});
  var journey=new NavigationJourney{BookingId=((Wusool.Web.AI.NavigationBookingGate.Lease)HttpContext.Items[typeof(Wusool.Web.AI.NavigationBookingGate.Lease)]!).BookingId,UserId=JourneyOwner,BranchId=input.BranchId,NavigationVersionId=route.GetProperty("navigationVersion").GetGuid(),State="manual-step-free",StartedAt=DateTimeOffset.UtcNow};db.Add(journey);
  db.Add(new NavigationJourneyStep{JourneyId=journey.Id,NodeId=input.From,Position=0,State="user-confirmed",OccurredAt=journey.StartedAt});
  for(var i=0;i<steps.Length;i++)db.Add(new NavigationJourneyStep{JourneyId=journey.Id,NodeId=steps[i].GetProperty("to").GetGuid(),Position=i+1,State="pending"});
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  return StatusCode(201,new{id=journey.Id,version=journey.Version,source="manual-user-confirmation",aiVerified=false});
 });
 [HttpGet("/api/users/me/indoor-journeys/{id:guid}")]
 public Task<IActionResult> ReadJourney(Guid id,CancellationToken ct)=>JourneyRun(async()=>{
  // A published-map decision and its instructions must come from one consistent
  // read. Mutations already own their serializable transaction.
  await using var readTransaction=db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
  var row=await db.NavigationJourneys.AsNoTracking().Where(j=>j.Id==id&&j.UserId==JourneyOwner).Select(j=>new{j.Id,j.BranchId,j.NavigationVersionId,j.BookingId,j.State,j.Version,j.CreatedAt,j.CompletedAt}).SingleOrDefaultAsync(ct);
  if(row==null)return NotFound(new{code="NOT_FOUND"});if(row.BookingId==null||!await HttpContext.RequestServices.GetRequiredService<Wusool.Web.AI.NavigationBookingGate>().Eligible(row.BookingId.Value,row.BranchId,JourneyOwner,ct))return StatusCode(403,new{code="NAVIGATION_REVOKED"});await ValidJourneyMap(row.BranchId,row.NavigationVersionId,row.CreatedAt,ct);
  var steps=await db.NavigationJourneySteps.AsNoTracking().Where(s=>s.JourneyId==id).OrderBy(s=>s.Position).Select(s=>new{s.Position,s.NodeId,s.State,s.OccurredAt}).ToListAsync(ct);
  var nodeIds=steps.Select(s=>s.NodeId).ToArray();
  var nodes=await db.Set<NavigationNode>().AsNoTracking().Where(n=>nodeIds.Contains(n.Id)&&n.NavigationVersionId==row.NavigationVersionId).Select(n=>new{n.Id,n.Label,n.FloorId,n.UpdatedAt}).ToListAsync(ct);
  if(nodes.Count!=steps.Count||nodes.Any(n=>n.UpdatedAt>row.CreatedAt))throw new ResourceFailure(409,"MAP_CHANGED","Reconfirm your start against the current map.");
  var floors=nodes.Select(n=>n.FloorId).Distinct().ToArray();if(floors.Any(f=>f==null)||await db.Set<Wusool.Domain.Schema.Catalog.BranchFloor>().AsNoTracking().CountAsync(f=>floors.Contains(f.Id)&&f.BranchId==row.BranchId,ct)!=floors.Length)throw new ResourceFailure(409,"MAP_CHANGED","Verified floor labels are no longer valid.");
  var edges=await db.Set<NavigationEdge>().AsNoTracking().Where(e=>e.NavigationVersionId==row.NavigationVersionId&&e.Accessible==true&&nodeIds.Contains(e.FromNodeId)&&nodeIds.Contains(e.ToNodeId)).Select(e=>new{e.FromNodeId,e.ToNodeId,e.Instruction,e.UpdatedAt}).ToListAsync(ct);
  var instructions=new List<object>();foreach(var step in steps){string? instruction=null;if(step.Position>0){var previous=steps[step.Position-1];var edge=edges.Where(e=>e.FromNodeId==previous.NodeId&&e.ToNodeId==step.NodeId&&!string.IsNullOrWhiteSpace(e.Instruction)&&e.UpdatedAt<=row.CreatedAt).OrderBy(e=>e.Instruction).FirstOrDefault();if(edge==null)throw new ResourceFailure(409,"MAP_CHANGED","Route evidence is no longer valid.");instruction=edge.Instruction;}instructions.Add(new{step.Position,step.State,step.OccurredAt,label=nodes.Single(n=>n.Id==step.NodeId).Label,instruction});}
  Response.Headers.ETag='"'+row.Version.ToString("N")+'"';return Ok(new{row.Id,row.BranchId,row.State,row.Version,row.CompletedAt,steps=row.State=="user-stopped"?new List<object>():instructions,source="manual-user-confirmation",aiVerified=false,warning="User-reported progress only. No live obstacle, location or safe-passage guarantee."});
 });
 async Task ValidJourneyMap(Guid branch,Guid? map,DateTimeOffset created,CancellationToken ct){
  if(!await db.Set<Branch>().AsNoTracking().AnyAsync(b=>b.Id==branch&&!b.IsDeleted&&b.Active&&b.IsPublished&&!b.Organization.IsDeleted&&b.Organization.Status=="active"&&b.Organization.ApprovalStatus=="approved",ct)||
   !await db.Set<NavigationVersion>().AsNoTracking().AnyAsync(v=>v.Id==map&&v.BranchId==branch&&v.State=="published"&&v.PublishedById!=null&&v.PublishedAt!=null&&v.UpdatedAt<=created&&!db.Set<NavigationVersion>().Any(newer=>newer.BranchId==branch&&newer.State=="published"&&newer.PublishedAt!=null&&newer.PublishedById!=null&&newer.Number>v.Number),ct))throw new ResourceFailure(409,"MAP_CHANGED","Published route evidence is unavailable; reconfirm your location.");
 }
 [HttpPost("/api/users/me/indoor-journeys/{id:guid}/confirm-step"),RequestSizeLimit(4096)]
 public Task<IActionResult> AdvanceJourney(Guid id,JsonElement body,CancellationToken ct)=>JourneyRun(async()=>{
  var input=ManagementController.Input<ConfirmStep>(body);if(!input.Confirmed||input.Position<1)throw new ResourceFailure(400,"VALIDATION_ERROR","Explicit physical landmark confirmation is required.");
  var tag=Request.Headers.IfMatch.ToString();if(tag.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Load journey first.");if(tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var expected))throw new ResourceFailure(400,"VALIDATION_ERROR","Strong ETag required.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var journey=await db.NavigationJourneys.SingleOrDefaultAsync(j=>j.Id==id&&j.UserId==JourneyOwner,ct);if(journey==null)return NotFound(new{code="NOT_FOUND"});if(journey.Version!=expected)return StatusCode(412,new{code="CONFLICT"});
  // Validate the complete stored path before each mutation, not only the submitted node.
  var valid=await ReadJourney(id,ct);if(valid is not OkObjectResult)return valid;
  if(journey.State!="manual-step-free")return Conflict(new{code="JOURNEY_CLOSED"});
  var steps=await db.NavigationJourneySteps.Where(s=>s.JourneyId==id).OrderBy(s=>s.Position).ToListAsync(ct);var next=steps.FirstOrDefault(s=>s.State=="pending");
  if(next==null||next.Position!=input.Position)return Conflict(new{code="STEP_ORDER_REQUIRED"});
  next.State="user-confirmed";next.OccurredAt=DateTimeOffset.UtcNow;
  if(!steps.Any(s=>s.State=="pending")){journey.State="user-reported-complete";journey.CompletedAt=next.OccurredAt;}
  db.Entry(journey).Property(j=>j.State).IsModified=true;
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);Response.Headers.ETag='"'+journey.Version.ToString("N")+'"';return Ok(new{id=journey.Id,version=journey.Version,state=journey.State,aiVerified=false});
 });
}


