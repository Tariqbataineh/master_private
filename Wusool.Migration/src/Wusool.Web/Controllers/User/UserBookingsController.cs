using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Bookings;
using Wusool.Application.Catalog;

namespace Wusool.Web.Controllers.User;
using Wusool.Web.Controllers.Api;

[Authorize(Roles="User")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserBookingsController(IConfiguration configuration):UserMvcController
{
    private IBookings Service=>HttpContext.RequestServices.GetRequiredService<IBookings>();
    private BookingActor Actor=>new(User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity is required."),User.FindFirstValue(ClaimTypes.Role)??"");
    private IActionResult Failure(int status,string code,string detail){var p=new ProblemDetails{Status=status,Title="Appointment operation could not be completed.",Detail=detail};p.Extensions["code"]=code;p.Extensions["traceId"]=HttpContext.TraceIdentifier;return new ObjectResult(p){StatusCode=status,ContentTypes={"application/problem+json"}};}
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action,params string[] query)
    {
        if(string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool")))return Failure(503,"STORAGE_UNAVAILABLE","Storage is not configured.");
        try{if(Request.Query.Any(q=>!query.Contains(q.Key,StringComparer.Ordinal)||q.Value.Count!=1))throw new ResourceFailure(400,"VALIDATION_ERROR","Unexpected query selector.");return await action();}
        catch(ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}catch(DbUpdateConcurrencyException){return Failure(412,"STALE_BOOKING","The booking changed; reload before retrying.");}catch(Exception e)when(e is DbException or DbUpdateException){return Failure(503,"STORAGE_UNAVAILABLE","Persistence was not confirmed. Retry a creation only with its original idempotency key and contents.");}
    }
    private Guid Expected(){var tag=Request.Headers.IfMatch.ToString();if(tag.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Load the booking before changing it.");if(tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var version))throw new ResourceFailure(400,"VALIDATION_ERROR","A single strong ETag is required.");return version;}
    private IActionResult Result(BookingData value,bool created=false){Response.Headers.ETag='"'+value.Version.ToString("N")+'"';return created?Created("/user/actions/bookings/"+value.Id,value):Ok(value);}
    [HttpGet("/user/actions/bookings")]
    public Task<IActionResult> List([FromQuery]int page=1,[FromQuery]int pageSize=50,CancellationToken ct=default)=>Execute(async()=>{if(page<1||page>100000||pageSize<1||pageSize>100)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid pagination.");return Ok(await Service.ListAsync(Actor,page,pageSize,ct));},"page","pageSize");
    [Authorize(Roles="User"),HttpGet("/user/actions/booking-availability")]
    public Task<IActionResult> Availability([FromQuery]Guid branchId,[FromQuery]Guid serviceId,[FromQuery]string date,[FromQuery]bool requiresAssistant=false,[FromQuery]Guid? excludeBookingId=null,CancellationToken ct=default)=>Execute(async()=>Ok(await Service.AvailabilityAsync(Actor.Id,branchId,serviceId,date,requiresAssistant,ct,excludeBookingId)),"branchId","serviceId","date","requiresAssistant","excludeBookingId");
    [HttpGet("/user/actions/bookings/{id:guid}")]
    public Task<IActionResult> Get(Guid id,CancellationToken ct)=>Execute(async()=>Result(await Service.GetAsync(Actor,id,ct)));
    [Authorize(Roles="User"),HttpGet("/user/actions/bookings/{id:guid}/tracking")]
    public Task<IActionResult> Tracking(Guid id,CancellationToken ct)=>Execute(async()=>Ok(await Service.TrackingAsync(Actor,id,ct)));
    private sealed record GuidanceInput(string Method);
    [Authorize(Roles="User"),HttpPatch("/user/actions/bookings/{id:guid}/guidance"),HttpPost("/user/actions/bookings/{id:guid}/guidance/edit")]
    public Task<IActionResult> Guidance(Guid id,[FromBody] JsonElement body,CancellationToken ct)=>Execute(async()=>Result(await Service.GuidanceAsync(Actor,id,Expected(),ManagementController.Input<GuidanceInput>(body).Method,ct)));
    [Authorize(Roles="User"),HttpPost("/user/actions/bookings"),RequestSizeLimit(16384)]
    public Task<IActionResult> Create([FromBody] JsonElement body,CancellationToken ct)=>Execute(async()=>{if(!Guid.TryParseExact(Request.Headers["Idempotency-Key"].ToString(),"D",out var key)||key==Guid.Empty)throw new ResourceFailure(400,"IDEMPOTENCY_REQUIRED","A single unique retry identifier is required.");return Result(await Service.CreateAsync(Actor,key,ManagementController.Input<BookingCreate>(body),ct),true);});
    [HttpGet("/user/actions/bookings/{id:guid}/history")]
    public Task<IActionResult> History(Guid id,CancellationToken ct)=>Execute(async()=>Ok(new{items=await Service.HistoryAsync(Actor,id,ct)}));
    [HttpPost("/user/actions/bookings/{id:guid}/journey"),RequestSizeLimit(8192)]
    public Task<IActionResult> Journey(Guid id,[FromBody] JsonElement body,CancellationToken ct)=>Execute(async()=>Result(await Service.ChangeAsync(Actor,id,Expected(),ManagementController.Input<JourneyCommand>(body),ct)));
    private sealed record CancelInput(string Reason,long ExpectedRevision);
    [HttpPost("/user/actions/bookings/{id:guid}/cancel"),RequestSizeLimit(8192)]
    public Task<IActionResult> Cancel(Guid id,[FromBody] JsonElement body,CancellationToken ct)=>Execute(async()=>{var v=ManagementController.Input<CancelInput>(body);return Result(await Service.ChangeAsync(Actor,id,Expected(),new("cancel",v.Reason,v.ExpectedRevision,"Asia/Amman"),ct));});
    [Authorize(Roles="User"),HttpGet("/user/actions/bookings/{id:guid}/pass")]
    public Task<IActionResult> Pass(Guid id,CancellationToken ct)=>Execute(async()=>Ok(await Service.PassAsync(Actor,id,ct)));
    private sealed record VerifyInput(Guid BookingId,string Payload,long ExpectedRevision);
    [HttpPatch("/user/actions/bookings/{id:guid}/appointment"),HttpPost("/user/actions/bookings/{id:guid}/appointment/edit"),RequestSizeLimit(8192)]
    public Task<IActionResult> Appointment(Guid id,[FromBody] JsonElement body,CancellationToken ct)=>Execute(async()=>Result(await Service.RescheduleAsync(Actor,id,Expected(),ManagementController.Input<AppointmentEdit>(body),ct)));
    private sealed record ResponseInput(bool Accept,string Reason,long ExpectedRevision);
    [Authorize(Roles="User"),HttpPost("/user/actions/bookings/{id:guid}/appointment/response"),RequestSizeLimit(8192)]
    public Task<IActionResult> Respond(Guid id,[FromBody] JsonElement body,CancellationToken ct)=>Execute(async()=>{var v=ManagementController.Input<ResponseInput>(body);return Result(await Service.RespondAsync(Actor,id,Expected(),v.ExpectedRevision,v.Accept,v.Reason,ct));});
}

