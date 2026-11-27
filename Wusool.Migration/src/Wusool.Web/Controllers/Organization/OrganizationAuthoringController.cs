using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Application.Catalog;
namespace Wusool.Web.Controllers.OrganizationPortal;
[Authorize(Roles="Organization"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OrganizationAuthoringController:OrganizationMvcController
{
 private sealed class UploadLease:IDisposable {static readonly SemaphoreSlim Slots=new(2);public UploadLease(){if(!Slots.Wait(0))throw new ResourceFailure(503,"UPLOAD_BUSY","Private upload capacity is busy; retry later.");}public void Dispose()=>Slots.Release();}
 private sealed record OfferStartCommand(Guid ApplicationVersion);
 [HttpPost("/org/actions/organizations/me/recruitment/offers/{id:guid}/employment-start")]
 public Task<IActionResult> OfferStart(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>Ok(await Service<IOrganizationPortal>().ConfirmOfferEmploymentAsync(Owner,id,Expected(),Input<OfferStartCommand>(body).ApplicationVersion,ct)),ct);
 [HttpGet("/org/actions/organizations/me/reception-context")]
 public Task<IActionResult> Reception(CancellationToken ct)=>Execute(async()=>Ok(await Service<IOrganizationPortal>().ReceptionContextAsync(Owner,ct)),ct);
 [HttpGet("/org/actions/organizations/me/visitor-cases/{id:guid}")]
 public Task<IActionResult> VisitorCase(Guid id,CancellationToken ct)=>Execute(async()=>Ok(await Service<IOrganizationPortal>().VisitorCaseAsync(Owner,id,ct)),ct);
 [HttpGet("/org/actions/organizations/me/visitor-cases/{id:guid}/attachments/{attachment:guid}")]
 public Task<IActionResult> CaseAttachment(Guid id,Guid attachment,CancellationToken ct)=>Execute(async()=>{var file=await Service<IOrganizationPortal>().VisitorCaseAttachmentAsync(Owner,id,attachment,ct);return file.Type.StartsWith("image/",StringComparison.Ordinal)?File(file.Bytes,file.Type):File(file.Bytes,file.Type,file.Name);},ct);
 private sealed record VisitorCaseCommand(string? Status,string? Reply);
 [HttpPost("/org/actions/organizations/me/visitor-cases/{id:guid}/save"),RequestSizeLimit(32768)]
 public Task<IActionResult> SaveCase(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>{var p=Input<VisitorCaseCommand>(body);return Ok(await Service<IOrganizationPortal>().UpdateVisitorCaseAsync(Owner,id,Expected(),p.Status,p.Reply,ct));},ct);
 [HttpGet("/org/actions/organizations/me/branch-review-history")]
 public Task<IActionResult> ReviewHistory(CancellationToken ct)=>Execute(async()=>Ok(await Service<IOrganizationPortal>().BranchReviewHistoryAsync(Owner,ct)),ct);
 [HttpPost("/org/actions/branches/{id:guid}/authored-media"),HttpPost("/org/actions/branches/{id:guid}/declaration-images"),RequestSizeLimit(101*1024*1024),RequestFormLimits(MultipartBodyLengthLimit=101*1024*1024)]
 public Task<IActionResult> Upload(Guid id,CancellationToken ct)=>Execute(async()=>{using var lease=new UploadLease();if(!Request.HasFormContentType)return StatusCode(415);var form=await Request.ReadFormAsync(ct);if(form.Files.Count!=1||form.Files[0].Name!="file"||form.Keys.Any(k=>k!="replaceMediaId")||form["replaceMediaId"].Count>1)return BadRequest();Guid? replace=null;if(form.ContainsKey("replaceMediaId")){if(!Guid.TryParseExact(form["replaceMediaId"],"D",out var value))return BadRequest();replace=value;}if(!Guid.TryParseExact(Request.Headers["Idempotency-Key"],"D",out var command)||command==Guid.Empty)return BadRequest();var file=form.Files[0];if(file.Length is <1 or >100*1024*1024)return StatusCode(413);using var bytes=new MemoryStream();await file.CopyToAsync(bytes,ct);var content=bytes.ToArray();if(file.ContentType is not("video/mp4" or "video/webm"))Wusool.Web.AI.VisionImages.Validate(file.FileName,file.ContentType,content);return Ok(await Service<IOrganizationPortal>().UploadAuthoredMediaAsync(Owner,id,command,replace,replace==null?null:Expected(),new(file.FileName,file.ContentType,content),ct,Request.Path.Value!.EndsWith("/declaration-images",StringComparison.Ordinal)));},ct);
 [HttpGet("/org/actions/branches/{id:guid}/declarations")]
 public Task<IActionResult> Declarations(Guid id,CancellationToken ct)=>Execute(async()=>Ok(await Service<IOrganizationPortal>().AccessibilityDeclarationAsync(Owner,id,ct)),ct);
 [HttpPost("/org/actions/branches/{id:guid}/declarations/save"),RequestSizeLimit(262144)]
 public Task<IActionResult> SaveDeclarations(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>Ok(await Service<IOrganizationPortal>().SaveAccessibilityDeclarationAsync(Owner,id,Expected(),Input<AccessibilityDeclaration>(body),ct)),ct);
 [HttpGet("/org/actions/branches/{id:guid}/authored-media")]
 public Task<IActionResult> Media(Guid id,CancellationToken ct)=>Execute(async()=>Ok(await Service<IOrganizationPortal>().AuthoredMediaAsync(Owner,id,ct)),ct);
 [HttpPost("/org/actions/branches/{id:guid}/authored-media/{media:guid}/save"),RequestSizeLimit(16384)]
 public Task<IActionResult> SaveMedia(Guid id,Guid media,[FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>Ok(await Service<IOrganizationPortal>().SaveMediaMetadataAsync(Owner,id,media,Expected(),Input<MediaMetadataCommand>(body).Metadata,ct)),ct);
}
