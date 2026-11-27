using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;

namespace Wusool.Web.Controllers.Api;

[Authorize(Roles="Admin,Organization")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class BranchHoursController(IConfiguration configuration):ApiControllerBase
{
    private IBranchHours Service=>HttpContext.RequestServices.GetRequiredService<IBranchHours>();
    private ManagementActor Actor=>new(User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity is required."),User.IsInRole("Admin"));
    private IActionResult Failure(int status,string code,string detail){var p=new ProblemDetails{Status=status,Title="Working hours could not be processed.",Detail=detail};p.Extensions["code"]=code;p.Extensions["traceId"]=HttpContext.TraceIdentifier;return new ObjectResult(p){StatusCode=status,ContentTypes={"application/problem+json"}};}
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action)
    {
        if(string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool")))return Failure(503,"STORAGE_UNAVAILABLE","Storage is not configured.");
        try{if(Request.Query.Count!=0)throw new ResourceFailure(400,"VALIDATION_ERROR","Unexpected query selectors.");return await action();}
        catch(ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}
        catch(DbUpdateConcurrencyException){return Failure(412,"STALE_SCHEDULE","The schedule changed. Reload before retrying.");}
        catch(Exception e)when(e is DbException or DbUpdateException){return Failure(503,"STORAGE_UNAVAILABLE","Storage is unavailable. Verify any unconfirmed save before retrying.");}
    }
    private Guid Expected(){var tag=Request.Headers.IfMatch.ToString();if(tag.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Load the schedule before changing it.");if(tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var version))throw new ResourceFailure(400,"VALIDATION_ERROR","A single strong schedule ETag is required.");return version;}
    private sealed record SaveInput(HoursInput Schedule,long HoursRevision,long? PendingRevision,string? Reason);
    private sealed record ReviewInput(string Decision,string Reason);
    [HttpGet("/api/branches/{id:guid}/hours")]
    public Task<IActionResult> Get(Guid id,CancellationToken ct)=>Execute(async()=>{var value=await Service.GetAsync(Actor,id,ct);Response.Headers.ETag='"'+value.Version.ToString("N")+'"';return Ok(value);});
    [HttpPut("/api/branches/{id:guid}/hours"),RequestSizeLimit(262144)]
    public Task<IActionResult> Save(Guid id,JsonElement body,CancellationToken ct)=>Execute(async()=>{var input=ManagementController.Input<SaveInput>(body);var value=await Service.SaveAsync(Actor,id,Expected(),input.HoursRevision,input.PendingRevision,input.Schedule,input.Reason,ct);Response.Headers.ETag='"'+value.View.Version.ToString("N")+'"';return Ok(value);});
    [Authorize(Roles="Admin"),HttpPost("/api/hours-change-requests/{id:guid}/decision"),RequestSizeLimit(8192)]
    public Task<IActionResult> Review(Guid id,JsonElement body,CancellationToken ct)=>Execute(async()=>{var input=ManagementController.Input<ReviewInput>(body);var value=await Service.ReviewAsync(Actor,id,Expected(),input.Decision,input.Reason,ct);Response.Headers.ETag='"'+value.Version.ToString("N")+'"';return Ok(value);});
}
