using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;

namespace Wusool.Web.Controllers.Api;

[Authorize(Roles="Organization,Admin")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class TicketServicesController(IConfiguration configuration):ApiControllerBase
{
    private ITicketServices Service=>HttpContext.RequestServices.GetRequiredService<ITicketServices>();
    private ManagementActor Actor=>new(User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity is required."),User.IsInRole("Admin"));
    private IActionResult Failure(int status,string code,string detail){var p=new ProblemDetails{Status=status,Title="Service configuration could not be completed.",Detail=detail};p.Extensions["code"]=code;p.Extensions["traceId"]=HttpContext.TraceIdentifier;return new ObjectResult(p){StatusCode=status,ContentTypes={"application/problem+json"}};}
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> operation,params string[] query)
    {
        if(string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool")))return Failure(503,"STORAGE_UNAVAILABLE","Storage is not configured.");
        try{if(Request.Query.Any(q=>!query.Contains(q.Key,StringComparer.Ordinal)||q.Value.Count!=1))throw new ResourceFailure(400,"VALIDATION_ERROR","Unsupported query selectors.");return await operation();}
        catch(ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}
        catch(DbUpdateConcurrencyException){return Failure(412,"CONFLICT","Service configuration changed. Reload before retrying.");}
        catch(Exception e)when(e is DbException or DbUpdateException){return Failure(503,"STORAGE_UNAVAILABLE","Persistence is unavailable. Reload before assuming an unconfirmed save succeeded.");}
    }
    private Guid Expected(){var tag=Request.Headers.IfMatch.ToString();if(tag.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Load the branch configuration before changing it.");if(tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var version))throw new ResourceFailure(400,"VALIDATION_ERROR","A single strong ETag is required.");return version;}
    private IActionResult List(TicketServiceList value){Response.Headers.ETag='"'+value.Version.ToString("N")+'"';return Ok(value);}
    private sealed record SaveInput(IReadOnlyList<TicketServiceEdit> Items);
    [AllowAnonymous,HttpGet("/api/branches/{id:guid}/ticket-services")]
    public Task<IActionResult> Get(Guid id,[FromQuery]bool manage=false,[FromQuery]bool published=false,CancellationToken ct=default)=>Execute(async()=>{
        if(manage&&User.Identity?.IsAuthenticated!=true)return Failure(401,"UNAUTHENTICATED","Server authentication is required.");
        if(manage&&!User.IsInRole("Organization")&&!User.IsInRole("Admin"))return Failure(403,"FORBIDDEN","Management portal authorization is required.");
        return List(await Service.ReadAsync(manage?Actor:null,id,published,ct));
    },"manage","published");
    [HttpPut("/api/branches/{id:guid}/ticket-services"),RequestSizeLimit(1048576)]
    public Task<IActionResult> Save(Guid id,JsonElement body,CancellationToken ct)=>Execute(async()=>{
        var input=ManagementController.Input<SaveInput>(body);return List(await Service.SaveAsync(Actor,id,Expected(),input.Items,ct));
    });
    [HttpGet("/api/branches/{id:guid}/booking-policy")]
    public Task<IActionResult> Policy(Guid id,CancellationToken ct)=>Execute(async()=>{var result=await Service.PolicyAsync(Actor,id,ct);Response.Headers.ETag='"'+result.Version.ToString("N")+'"';return Ok(new{policy=result.Policy,version=result.Version});});
    [HttpPut("/api/branches/{id:guid}/booking-policy"),RequestSizeLimit(8192)]
    public Task<IActionResult> PolicySave(Guid id,JsonElement body,CancellationToken ct)=>Execute(async()=>{var version=await Service.SavePolicyAsync(Actor,id,Expected(),ManagementController.Input<BookingPolicy>(body),ct);Response.Headers.ETag='"'+version.ToString("N")+'"';return Ok(new{version});});
}
