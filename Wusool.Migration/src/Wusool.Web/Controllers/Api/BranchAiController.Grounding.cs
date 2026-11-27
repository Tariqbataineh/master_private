using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Navigation;
using Wusool.Web.AI;
namespace Wusool.Web.Controllers.Api;
public sealed partial class BranchAiController
{
 async Task<string> Grounding(Guid branch,CancellationToken ct){var label=await db.Set<Branch>().AsNoTracking().Where(b=>b.Id==branch&&!b.IsDeleted).Select(b=>new{b.Id,b.Name}).SingleAsync(ct);var services=await db.Set<BranchService>().AsNoTracking().Where(s=>s.BranchId==branch&&s.Active&&s.Service.Active).OrderBy(s=>s.ServiceId).Select(s=>new{s.ServiceId,s.Service.Name}).Take(50).ToListAsync(ct);var version=await db.Set<NavigationVersion>().AsNoTracking().Where(v=>v.BranchId==branch&&v.State=="published"&&v.PublishedAt!=null&&v.PublishedById!=null).OrderByDescending(v=>v.Number).Select(v=>(Guid?)v.Id).FirstOrDefaultAsync(ct);var landmarks=await db.Set<NavigationNode>().AsNoTracking().Where(n=>n.NavigationVersionId==version).OrderBy(n=>n.Id).Select(n=>new{n.Id,n.Label,n.Kind}).Take(50).ToListAsync(ct);var raw=await db.Set<AiAnalysisJob>().AsNoTracking().Where(j=>j.BranchId==branch&&j.State=="vision-reviewed"&&j.ResultJson!=null).OrderByDescending(j=>j.CompletedAt).ThenBy(j=>j.Id).Take(5).Select(j=>new{j.Id,j.ResultJson}).ToListAsync(ct);var examples=raw.Select(j=>new{jobId=j.Id,example=JsonSerializer.Deserialize<VisionEnvelope>(j.ResultJson!,VisionEnvelope.Json)}).Where(j=>j.example?.Reviewed==true).Select(j=>new{j.jobId,j.example!.Sha256,j.example.NodeId,observations=(j.example.ReviewedObservations??j.example.Result.Observations).Take(5)});return JsonSerializer.Serialize(new{branch=label,services,landmarks,reviewedExamples=examples},VisionEnvelope.Json);}
}
