using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Catalog;
using Wusool.Web.Configuration;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminMediaController
{
 public const string PublicLibrary="explicit-public-admin-image",PublicRetired="explicit-public-admin-image-retired";
 private sealed record PublishImage(bool ConfirmPublic,string Reason);
 [HttpPost("/api/admin/media/{id:guid}/public-copy"),RequestSizeLimit(4096)]
 public Task<IActionResult> PublishCopy(Guid id,JsonElement body,CancellationToken ct)=>Run(async()=>{
  var input=ManagementController.Input<PublishImage>(body);var expected=Expected();if(!input.ConfirmPublic||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)return BadRequest();if(!Guid.TryParseExact(Request.Headers["Idempotency-Key"],"D",out var command)||command==Guid.Empty)return BadRequest();
  var copyId=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("public-copy|"+Actor+"|"+id+"|"+command)).AsSpan(0,16));await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var source=await db.MediaAssets.AsNoTracking().SingleOrDefaultAsync(m=>m.Id==id&&m.UploadedById==Actor&&m.AvailabilityState==Active,ct);if(source==null)return NotFound();var copy=await db.MediaAssets.SingleOrDefaultAsync(m=>m.Id==copyId,ct);if(copy!=null){if(copy.UploadedById!=Actor||copy.AvailabilityState!=PublicLibrary||copy.ContentHash==null||source.ContentHash==null||!CryptographicOperations.FixedTimeEquals(copy.ContentHash,source.ContentHash))return Conflict();await VerifiedPublicBytes(copy,ct);await tx.CommitAsync(ct);await files.ConfirmAsync(copy.StorageKey!,ct);return Ok(new{copy.Id,copy.Version,url="/api/public-media/"+copy.Id});}
  if(source.Version!=expected)return StatusCode(412);var bytes=await VerifiedBytes(source,ct);var key=await files.WriteAsync(bytes,ct);copy=new MediaAsset{Id=copyId,StorageKey=key,OriginalName=source.OriginalName,ContentType=source.ContentType,Length=bytes.Length,ContentHash=SHA256.HashData(bytes),UploadedById=Actor,AvailabilityState=PublicLibrary,ScanState=source.ScanState};db.Add(copy);db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=Actor,Action="publish-explicit-image-copy",ResourceType="media",ResourceId=copyId.ToString(),Reason="Source "+id+"; "+input.Reason.Trim(),OccurredAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);await files.ConfirmAsync(key,ct);return Ok(new{copy.Id,copy.Version,url="/api/public-media/"+copy.Id});
 });
 async Task<byte[]> VerifiedPublicBytes(MediaAsset m,CancellationToken ct){if(m.AvailabilityState!=PublicLibrary||m.StorageKey==null||m.ContentHash==null||m.OriginalName==null||m.ContentType==null)throw new ResourceFailure(404,"NOT_FOUND","Published image not available.");var bytes=await files.ReadAsync(m.StorageKey,ct);if(bytes.LongLength!=m.Length||!CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes),m.ContentHash))throw new ResourceFailure(503,"MEDIA_INTEGRITY","Published bytes require review.");UserMedia.Validate(m.OriginalName,m.ContentType,bytes);return bytes;}
 [AllowAnonymous,HttpGet("/api/public-media/{id:guid}")]
 public Task<IActionResult> PublicImage(Guid id,CancellationToken ct)=>Run(async()=>{var m=await db.MediaAssets.AsNoTracking().SingleOrDefaultAsync(m=>m.Id==id&&m.AvailabilityState==PublicLibrary,ct);if(m==null)return NotFound();var bytes=await VerifiedPublicBytes(m,ct);Response.Headers.CacheControl="no-store";return File(bytes,m.ContentType!);});
 [HttpGet("/api/admin/media/public-copies")]
 public Task<IActionResult> PublicCopies([FromQuery]int page=1,CancellationToken ct=default)=>Run(async()=>{if(page is <1 or >100000)return BadRequest();var q=db.MediaAssets.AsNoTracking().Where(m=>m.AvailabilityState==PublicLibrary||m.AvailabilityState==PublicRetired);return Ok(new{page,total=await q.CountAsync(ct),items=await q.OrderByDescending(m=>m.CreatedAt).ThenBy(m=>m.Id).Skip((page-1)*100).Take(100).Select(m=>new{m.Id,name=m.OriginalName,m.Version,status=m.AvailabilityState,m.ScanState,canRetract=m.UploadedById==Actor&&m.AvailabilityState==PublicLibrary,url=m.AvailabilityState==PublicLibrary?"/api/public-media/"+m.Id:null}).ToListAsync(ct)});},"page");
 [HttpPost("/api/admin/media/{id:guid}/retract-public"),RequestSizeLimit(4096)]
 public Task<IActionResult> RetractPublic(Guid id,JsonElement body,CancellationToken ct)=>Run(async()=>{var input=ManagementController.Input<PublishImage>(body);var expected=Expected();if(string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)return BadRequest();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var row=await db.MediaAssets.SingleOrDefaultAsync(m=>m.Id==id&&m.AvailabilityState==PublicLibrary&&m.UploadedById==Actor,ct);if(row==null)return NotFound();if(row.Version!=expected)return StatusCode(412);var raw=await db.Set<Wusool.Domain.Schema.Administration.ConfigurationVersion>().AsNoTracking().Where(v=>v.ResourceType=="ui-components"&&v.ResourceKey=="global"&&v.State=="published").OrderByDescending(v=>v.Number).Select(v=>v.DefinitionJson).FirstOrDefaultAsync(ct);var versions=db.Set<Wusool.Domain.Schema.Administration.ConfigurationVersion>().AsNoTracking();if(await Referenced(id,ct)||raw!=null&&PortalUiConfiguration.Decode<PortalComponentLibrary>(raw).Items.Any(i=>i.MediaAssetId==id))return Conflict(new{code="MEDIA_IN_USE"});row.AvailabilityState=PublicRetired;db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=Actor,Action="retract-public-image-retain",ResourceType="media",ResourceId=id.ToString(),Reason=input.Reason.Trim(),OccurredAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(new{row.Id,row.Version,publicAccess=false,bytesRetained=true});});
}
