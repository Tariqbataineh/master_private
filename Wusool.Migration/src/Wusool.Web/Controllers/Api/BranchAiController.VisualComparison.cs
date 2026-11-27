using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Administration;
using Wusool.Web.AI.Localization;
namespace Wusool.Web.Controllers.Api;
public sealed partial class BranchAiController
{
 public sealed record VisualComparison(string State,string? Fingerprint,int? Dimensions,double? Milliseconds,Guid? ReviewedReferenceVersion,double? RawCosine,string Boundary);
 async Task<VisualComparison> CompareVisual(Guid branch,byte[] bytes,string type,CancellationToken ct){
  if(type=="video/mp4")return new("individual-reviewed-frames-required",null,null,null,null,null,"A video is not a labeled floor or landmark.");
  var encoder=HttpContext.RequestServices.GetRequiredService<IFastVisionEncoder>();
  try{
   var result=await encoder.Encode(bytes,type,ct);
   var q=db.Set<ConfigurationVersion>().AsNoTracking();var records=await q.Where(r=>r.ResourceType=="localization-capture"&&r.ResourceKey.StartsWith(branch+"/")&&r.State=="verified"&&!q.Any(n=>n.ResourceType==r.ResourceType&&n.ResourceKey==r.ResourceKey&&n.Number>r.Number)).OrderBy(r=>r.Id).Take(2001).Select(r=>new{r.Id,r.DefinitionJson}).ToListAsync(ct);
   if(records.Count>2000)return new("reference-index-review-required",result.Fingerprint,result.Vector.Length,result.Milliseconds,null,null,"Bounded comparison; no truncated gallery result is accepted.");
   var candidates=records.Select(r=>new{r.Id,Capture=JsonSerializer.Deserialize<Capture>(r.DefinitionJson,LocalizationJson)}).Where(r=>r.Capture?.BranchId==branch&&r.Capture.VerifiedBy!=null&&r.Capture.FloorId!=null&&r.Capture.NodeId!=null&&r.Capture.ModelFingerprint==result.Fingerprint&&r.Capture.Vector.Length==result.Vector.Length).Select(r=>new{r.Id,Similarity=AccuracyEngine.Cosine(result.Vector,r.Capture!.Vector)}).OrderByDescending(r=>r.Similarity).ThenBy(r=>r.Id).FirstOrDefault();
   return new(candidates==null?"no-reviewed-matching-reference":"comparison-only",result.Fingerprint,result.Vector.Length,result.Milliseconds,candidates?.Id,candidates?.Similarity,"Raw cosine is not confidence, facility verification, a measurement, floor localization or an approved score. Published calibration and start confirmation remain mandatory.");
  }catch(ResourceFailure e){return new(e.Code,null,null,null,null,null,"Encoder unavailable; no vector/reference result was fabricated. Semantic observations remain independently unverified.");}
 }
}
