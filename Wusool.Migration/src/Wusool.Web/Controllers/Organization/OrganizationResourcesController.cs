using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Application.Catalog;
using Wusool.Application.Billing;
using Wusool.Application.Bookings;

namespace Wusool.Web.Controllers.OrganizationPortal;

[Authorize(Roles="Organization"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OrganizationResourcesController : OrganizationMvcController
{
 [HttpGet("/org/actions/organizations/me/recruitment/applications/{id:guid}/cv")]
 public Task<IActionResult> ApplicationCv(Guid id,CancellationToken ct)=>Execute(async()=>{var file=await Service<IOrganizationPortal>().ApplicationCvAsync(Owner,id,ct);return File(file.Bytes,"application/octet-stream",file.Name);},ct);
 [HttpPost("/org/actions/organizations/me/support-requests/{id:guid}/attachment"),RequestSizeLimit(9*1024*1024),RequestFormLimits(MultipartBodyLengthLimit=9*1024*1024)]
 public Task<IActionResult> SupportAttachment(Guid id,CancellationToken ct)=>Execute(async()=>{
  if(!Request.HasFormContentType)throw new ResourceFailure(415,"INVALID_FILE","Multipart form required.");var form=await Request.ReadFormAsync(ct);if(form.Files.Count!=1||form.Files[0].Name!="file"||form.Keys.Any(k=>k!="__RequestVerificationToken"))throw new ResourceFailure(400,"VALIDATION_ERROR","One attachment file required.");var file=form.Files[0];if(file.Length>8*1024*1024)return StatusCode(413);using var bytes=new MemoryStream();await file.CopyToAsync(bytes,ct);return Ok(await Service<IOrganizationPortal>().AttachSupportAsync(Owner,id,Expected(),new(file.FileName,file.ContentType,bytes.ToArray()),ct));
 },ct);
 [HttpGet("/org/actions/organizations/me/support-attachments/{id:guid}/download")]
 public Task<IActionResult> SupportDownload(Guid id,CancellationToken ct)=>Execute(async()=>{var file=await Service<IOrganizationPortal>().DownloadSupportAttachmentAsync(Owner,id,ct);return File(file.Bytes,"application/octet-stream",file.Name);},ct);
 [HttpGet("/org/actions/organizations/me")]
 public Task<IActionResult> Me(CancellationToken ct)=>Execute(async()=>{var v=await Service<ICatalogManagement>().OrganizationAsync(Actor,(await Context(ct)).OrganizationId,ct);return Versioned(v,v.Version);},ct);
 [HttpGet("/org/actions/organizations/me/access")]
 public Task<IActionResult> Access(CancellationToken ct)=>Execute(async()=>{var context=await Context(ct);var subscription=await Service<ISubscriptions>().CurrentAsync(context.OrganizationId,ct);return Ok(new{state=subscription is null?"subscription-required":"ready",membership=context,subscription});},ct);
 [HttpGet("/org/actions/organizations/me/branches")]
 public Task<IActionResult> Branches(CancellationToken ct)=>Execute(async()=>Ok(new{items=await Service<ICatalogManagement>().BranchesAsync(Actor,(await Context(ct)).OrganizationId,ct)}),ct);
 [HttpGet("/org/actions/branches/{id:guid}")]
 public Task<IActionResult> Branch(Guid id,CancellationToken ct)=>Execute(async()=>{var v=await Service<ICatalogManagement>().BranchAsync(Actor,id,ct);return Versioned(v,v.Version);},ct);
 [HttpPost("/org/actions/organizations/me/branches"),RequestSizeLimit(65536)]
 public Task<IActionResult> CreateBranch([FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>{
  if(Request.Headers.IfNoneMatch.ToString()!="*"||Request.Headers.IfMatch.Count!=0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Explicit creation requires If-None-Match: *.");
  if(!Guid.TryParseExact(Request.Headers["Idempotency-Key"].ToString(),"D",out var key)||key==Guid.Empty)throw new ResourceFailure(400,"IDEMPOTENCY_REQUIRED","Retry identifier required.");
  var v=await Service<ICatalogManagement>().SaveBranchAsync(Actor,(await Context(ct)).OrganizationId,null,null,Input<BranchEdit>(body),key,ct);await Readiness(v.Id,ct);return Versioned(v,v.Version,201);
 },ct);
 [HttpPost("/org/actions/branches/{id:guid}/save"),RequestSizeLimit(65536)]
 public Task<IActionResult> SaveBranch(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>{var expected=Expected();var prior=await Service<ICatalogManagement>().BranchAsync(Actor,id,ct);var v=await Service<ICatalogManagement>().SaveBranchAsync(Actor,prior.OrganizationId,id,expected,Input<BranchEdit>(body),null,ct);await Readiness(id,ct);return Versioned(v,v.Version);},ct);
 private async Task Readiness(Guid id,CancellationToken ct){var result=await Service<Wusool.Web.AI.BranchReadiness>().Calculate(id,ct);Response.Headers["X-Wusool-Readiness-Fingerprint"]=result.Fingerprint;}
 [HttpPost("/org/actions/branches/{id:guid}/delete")]
 public Task<IActionResult> DeleteBranch(Guid id,CancellationToken ct)=>Execute(async()=>{if(Request.ContentLength is >0||Request.Headers.ContainsKey("Transfer-Encoding"))throw new ResourceFailure(400,"VALIDATION_ERROR","No body accepted.");await Service<ICatalogManagement>().DeleteDraftAsync(Actor,id,Expected(),ct);return NoContent();},ct);
 [HttpGet("/org/actions/branches/{id:guid}/hours")]
 public Task<IActionResult> Hours(Guid id,CancellationToken ct)=>Execute(async()=>{var v=await Service<IBranchHours>().GetAsync(Actor,id,ct);return Versioned(v,v.Version);},ct);
 private sealed record HoursInputCommand(HoursInput Schedule,long HoursRevision,long? PendingRevision,string? Reason);
 [HttpPost("/org/actions/branches/{id:guid}/hours/save"),RequestSizeLimit(262144)]
 public Task<IActionResult> SaveHours(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>{var p=Input<HoursInputCommand>(body);var v=await Service<IBranchHours>().SaveAsync(Actor,id,Expected(),p.HoursRevision,p.PendingRevision,p.Schedule,p.Reason,ct);return Versioned(v,v.View.Version);},ct);
 [HttpGet("/org/actions/branches/{id:guid}/ticket-services")]
 public Task<IActionResult> Services(Guid id,[FromQuery]bool manage=false,[FromQuery]bool published=false,CancellationToken ct=default)=>Execute(async()=>{var v=await Service<ITicketServices>().ReadAsync(Actor,id,published,ct);return Versioned(v,v.Version);},ct,"manage","published");
 private sealed record ServicesInput(IReadOnlyList<TicketServiceEdit> Items);
 [HttpPost("/org/actions/branches/{id:guid}/ticket-services/save"),RequestSizeLimit(1048576)]
 public Task<IActionResult> SaveServices(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>{var v=await Service<ITicketServices>().SaveAsync(Actor,id,Expected(),Input<ServicesInput>(body).Items,ct);return Versioned(v,v.Version);},ct);
 [HttpGet("/org/actions/branches/{id:guid}/booking-policy")]
 public Task<IActionResult> Policy(Guid id,CancellationToken ct)=>Execute(async()=>{var v=await Service<ITicketServices>().PolicyAsync(Actor,id,ct);return Versioned(new{policy=v.Policy,version=v.Version},v.Version);},ct);
 [HttpPost("/org/actions/branches/{id:guid}/booking-policy/save"),RequestSizeLimit(8192)]
 public Task<IActionResult> SavePolicy(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>{var version=await Service<ITicketServices>().SavePolicyAsync(Actor,id,Expected(),Input<BookingPolicy>(body),ct);return Versioned(new{version},version);},ct);
 private BookingActor BookingActor=>new(Owner,"Organization");
 [HttpGet("/org/actions/bookings")]
 public Task<IActionResult> Bookings([FromQuery]int page=1,[FromQuery]int pageSize=50,CancellationToken ct=default)=>Execute(async()=>{if(page<1||page>100000||pageSize<1||pageSize>100)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid pagination.");return Ok(await Service<IBookings>().ListAsync(BookingActor,page,pageSize,ct));},ct,"page","pageSize");
 [HttpGet("/org/actions/bookings/{id:guid}")]
 public Task<IActionResult> Booking(Guid id,CancellationToken ct)=>Execute(async()=>{var v=await Service<IBookings>().GetAsync(BookingActor,id,ct);return Versioned(v,v.Version);},ct);
 [HttpGet("/org/actions/bookings/{id:guid}/history")]
 public Task<IActionResult> BookingHistory(Guid id,CancellationToken ct)=>Execute(async()=>Ok(new{items=await Service<IBookings>().HistoryAsync(BookingActor,id,ct)}),ct);
 [HttpPost("/org/actions/bookings/{id:guid}/journey"),RequestSizeLimit(8192)]
 public Task<IActionResult> Journey(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>{var v=await Service<IBookings>().ChangeAsync(BookingActor,id,Expected(),Input<JourneyCommand>(body),ct);return Versioned(v,v.Version);},ct);
 [HttpPost("/org/actions/bookings/{id:guid}/appointment/edit"),RequestSizeLimit(8192)]
 public Task<IActionResult> Reschedule(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>{var v=await Service<IBookings>().RescheduleAsync(BookingActor,id,Expected(),Input<AppointmentEdit>(body),ct);return Versioned(v,v.Version);},ct);
 private sealed record VerifyInput(Guid BookingId,string Payload,long ExpectedRevision);
 [HttpPost("/org/actions/visits/verify"),RequestSizeLimit(4096)]
 public Task<IActionResult> Verify([FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>{var p=Input<VerifyInput>(body);var v=await Service<IBookings>().VerifyAsync(BookingActor,p.BookingId,Expected(),p.ExpectedRevision,p.Payload,ct);return Versioned(v,v.Version);},ct);
}
