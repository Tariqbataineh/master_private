using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Catalog;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Navigation;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.AI;
public sealed record FloorCriterionDecision(Guid FloorId,Guid FloorVersion,string Criterion,string? Declaration,bool Available,string Method,string Reason,string Reviewer,Guid[] MediaIds,string EvidenceFingerprint);
public sealed record FloorCriterionEvidence(Guid FloorId,Guid FloorVersion,string Floor,string Criterion,string? Declaration,string State,bool? VerifiedAvailable,string Limitation,Guid[] MediaIds,Guid[] SuggestedByAnalysis);
public sealed class FloorAccessibilityEvidence(WusoolDbContext db)
{
 public static readonly string[] Keys=["accessibleEntrance","entranceRamp","accessibleParking","stairs","elevator","accessibleRestroom","widePathways","automaticDoors","tactilePaving","brailleSigns","hearingSupport","wheelchairAvailable","staffAssistance"];
 static readonly Dictionary<string,string[]> Kinds=new(){["accessibleEntrance"]=["door"],["entranceRamp"]=["ramp"],["accessibleParking"]=["sign"],["stairs"]=["stairs"],["elevator"]=["elevator"],["accessibleRestroom"]=[],["widePathways"]=["corridor"],["automaticDoors"]=["door"],["tactilePaving"]=[],["brailleSigns"]=["sign"],["hearingSupport"]=[],["wheelchairAvailable"]=[],["staffAssistance"]=[]};
 public static string Key(Guid branch,Guid floor,string criterion)=>branch+"/"+floor+"/"+criterion;
 public static string Limitation(string key)=>key=="stairs"?"Image evidence can support stairs presence only. Presence is not a positive accessibility benefit; an explicit approved target/applicability is required.":"Photos/object labels cannot prove dimensions, slope, operation, compliance, hearing support, staff or equipment availability. Independent physical/administrative verification is required.";
 public async Task<string> Fingerprint(Guid branch,Guid floor,Guid[] mediaIds,CancellationToken ct){var links=await(from l in db.Set<BranchMedia>().AsNoTracking() join m in db.MediaAssets.AsNoTracking() on l.MediaAssetId equals m.Id where l.BranchId==branch&&mediaIds.Contains(m.Id) orderby m.Id select new{m.Id,m.ContentHash,m.Length,m.Version,l.AuthoringMetadataJson}).ToListAsync(ct);if(links.Select(m=>m.Id).Distinct().Count()!=mediaIds.Length)throw new ResourceFailure(400,"INVALID_FLOOR_EVIDENCE","Evidence must belong to this branch.");return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(links))));}
 public async Task<FloorCriterionEvidence[]> Read(Guid branch,CancellationToken ct){
  var floors=await db.Set<BranchFloor>().AsNoTracking().Where(f=>f.BranchId==branch).OrderBy(f=>f.Position).ThenBy(f=>f.Id).Select(f=>new{f.Id,f.Name,f.Version,f.DeclaredAccessibilityJson}).ToListAsync(ct);
  var q=db.Set<ConfigurationVersion>().AsNoTracking();var decisions=await q.Where(v=>v.ResourceType=="floor-accessibility-review"&&v.ResourceKey.StartsWith(branch+"/")&&v.State=="reviewed"&&!q.Any(n=>n.ResourceType==v.ResourceType&&n.ResourceKey==v.ResourceKey&&n.Number>v.Number)).Select(v=>v.DefinitionJson).ToListAsync(ct);
  var reviewed=decisions.Select(j=>JsonSerializer.Deserialize<FloorCriterionDecision>(j,VisionEnvelope.Json)!).ToArray();
  var assets=await(from l in db.Set<BranchMedia>().AsNoTracking() join m in db.MediaAssets.AsNoTracking() on l.MediaAssetId equals m.Id where l.BranchId==branch select new{m.Id,m.ContentHash,m.Length,m.Version,l.AuthoringMetadataJson}).ToListAsync(ct);
  var jobs=await db.Set<AiAnalysisJob>().AsNoTracking().Where(j=>j.BranchId==branch&&j.ResultJson!=null&&(j.State=="vision-reviewed"||j.State=="vision-unreviewed")).Select(j=>new{j.Id,j.ResultJson}).ToListAsync(ct);var observations=jobs.Select(j=>new{j.Id,Envelope=JsonSerializer.Deserialize<VisionEnvelope>(j.ResultJson!,VisionEnvelope.Json)}).ToArray();
  var rows=new List<FloorCriterionEvidence>();foreach(var f in floors){var declaration=f.DeclaredAccessibilityJson==null?null:JsonSerializer.Deserialize<FloorDeclaration>(f.DeclaredAccessibilityJson,VisionEnvelope.Json);if(declaration?.Archived==true)continue;
   var linked=assets.Where(a=>{var metadata=a.AuthoringMetadataJson==null?null:JsonSerializer.Deserialize<BranchMediaMetadata>(a.AuthoringMetadataJson,VisionEnvelope.Json);return metadata?.Archived!=true&&(metadata?.FloorId==f.Id||declaration?.Media.Values.Any(m=>m.Contains(a.Id))==true);}).Select(a=>a.Id).Distinct().ToArray();
   foreach(var key in Keys){var declared=declaration?.Accessibility.GetValueOrDefault(key);var suggestions=observations.Where(j=>j.Envelope!=null&&linked.Contains(j.Envelope.MediaId)&&j.Envelope.Result.Observations.Any(o=>Kinds[key].Contains(o.Kind))).Select(j=>j.Id).ToArray();var decision=reviewed.SingleOrDefault(r=>r.FloorId==f.Id&&r.Criterion==key);bool? verified=null;var state=suggestions.Length>0?"supported-not-independently-verified":"requires-physical-or-administrative-verification";
    if(declared is null or "not-sure")state="unknown";
    if(decision!=null&&decision.FloorVersion==f.Version&&decision.Declaration==declared){var selected=assets.Where(a=>decision.MediaIds.Contains(a.Id)).OrderBy(a=>a.Id).ToArray();var fp=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(selected))));if(selected.Select(a=>a.Id).Distinct().Count()==decision.MediaIds.Length&&decision.MediaIds.All(linked.Contains)&&fp==decision.EvidenceFingerprint){verified=decision.Available;state=declared is null or "not-sure"?"unknown":(declared=="available")!=verified?"contradicted":"verified-by-adequate-evidence";}}
    rows.Add(new(f.Id,f.Version,f.Name,key,declared,state,verified,Limitation(key),linked,suggestions));
   }
  }return rows.ToArray();
 }
}
