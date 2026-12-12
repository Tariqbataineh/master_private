using System.Data;
using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Bookings;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Tracking;
namespace Wusool.Web.Controllers;
[Authorize(Roles="User,Organization"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OutdoorTrackingController(OutdoorTracking service,RoadRoutes routes,WusoolDbContext db):Controller
{
 async Task<IActionResult> Run(Func<Task<IActionResult>> action){try{if(Request.Query.Count!=0)return BadRequest();return await action();}catch(ResourceFailure e){return StatusCode(e.Status,new{code=e.Code,message=e.Message});}catch(DbUpdateConcurrencyException){return StatusCode(412,new{code="STALE_VERSION"});}catch(Exception e)when(e is DbException or DbUpdateException){return StatusCode(503,new{code="TRACKING_STORAGE_UNAVAILABLE",message="Tracking storage unavailable; no local fallback."});}}
 Guid Expected(){var tag=Request.Headers.IfMatch.ToString();if(tag.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Strong version required.");if(tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var v))throw new ResourceFailure(400,"INVALID_VERSION","Single strong ETag required.");return v;}
 sealed record StartInput(Guid BookingVersion,long BookingRevision,bool Consent);
 sealed record EndInput(bool Arrived,Guid BookingVersion,long BookingRevision);
 [Authorize(Roles="User"),ValidateAntiForgeryToken,HttpPost("/user/actions/bookings/{booking:guid}/outdoor/start")]
 public Task<IActionResult> Start(Guid booking,[FromBody]JsonElement body,CancellationToken ct)=>Run(async()=>{var p=Wusool.Web.Controllers.Api.ManagementController.Input<StartInput>(body);var row=await service.Start(User,booking,p.BookingVersion,p.BookingRevision,p.Consent,ct);return StatusCode(201,new{row.Id,row.Version,row.ExpiresAt});});
 [HttpGet("/user/actions/bookings/{booking:guid}/outdoor"),HttpGet("/org/actions/bookings/{booking:guid}/outdoor")]
 public Task<IActionResult> Read(Guid booking,CancellationToken ct)=>Run(async()=>Ok(await service.Read(User,booking,ct)));
 [Authorize(Roles="User"),ValidateAntiForgeryToken,HttpPost("/user/actions/outdoor/{id:guid}/position")]
 public Task<IActionResult> Position(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(async()=>{var p=Wusool.Web.Controllers.Api.ManagementController.Input<GpsObservation>(body);var s=await service.Position(User,id,Expected(),p,ct);return Ok(new{s.Id,s.Version,s.ReceivedAt,s.ExpiresAt});});
 [Authorize(Roles="User"),ValidateAntiForgeryToken,HttpPost("/user/actions/outdoor/{id:guid}/end")]
 public Task<IActionResult> End(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(async()=>{var p=Wusool.Web.Controllers.Api.ManagementController.Input<EndInput>(body);await service.End(User,id,Expected(),p.Arrived,p.BookingRevision,p.BookingVersion,ct);return Ok(new{state=p.Arrived?"arrived":"stopped",qrVerified=false});});
 [ValidateAntiForgeryToken,HttpPost("/user/actions/bookings/{booking:guid}/outdoor/route"),HttpPost("/org/actions/bookings/{booking:guid}/outdoor/route")]
 public Task<IActionResult> Route(Guid booking,CancellationToken ct)=>Run(async()=>{
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var b=await service.Scope(User,booking,false,ct);var s=await db.Set<OutdoorTrackingSession>().Where(s=>s.BookingId==booking&&s.State=="active").OrderByDescending(s=>s.StartedAt).FirstOrDefaultAsync(ct);
  if(s==null||!OutdoorTracking.Eligible(b)||s.ExpiresAt<=DateTimeOffset.UtcNow||s.ReceivedAt<DateTimeOffset.UtcNow.AddSeconds(-30)||s.Latitude==null||s.Longitude==null)return Conflict(new{code="FRESH_GPS_REQUIRED"});var shared=routes.SharedRoute(booking,s.Latitude.Value,s.Longitude.Value);if(shared!=null)return Ok(shared);if(s.RouteRequestedAt>DateTimeOffset.UtcNow.AddSeconds(-90))return StatusCode(429,new{code="ROUTE_RECALCULATION_THROTTLED"});var branch=await db.Set<Wusool.Domain.Catalog.Branch>().AsNoTracking().SingleAsync(x=>x.Id==b.BranchId,ct);if(branch.Latitude is not >=-90 or >90||branch.Longitude is not >=-180 or >180)return Conflict(new{code="DESTINATION_COORDINATES_REQUIRED"});s.RouteRequestedAt=DateTimeOffset.UtcNow;await db.SaveChangesAsync(ct);var lat=s.Latitude.Value;var lng=s.Longitude.Value;await tx.CommitAsync(ct);var result=await routes.Compute(booking,lat,lng,branch.Latitude.Value,branch.Longitude.Value,ct);var current=await service.Scope(User,booking,false,ct);if(!OutdoorTracking.Eligible(current)||!await db.Set<OutdoorTrackingSession>().AsNoTracking().AnyAsync(row=>row.Id==s.Id&&row.State=="active"&&row.ExpiresAt>DateTimeOffset.UtcNow&&row.ReceivedAt>DateTimeOffset.UtcNow.AddSeconds(-30),ct))return StatusCode(403);return Ok(result);
 });
}
