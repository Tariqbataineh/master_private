using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Communication;

namespace Wusool.Web.Controllers.OrganizationPortal;
using Wusool.Web.Controllers.Api;

[Authorize(Roles="Organization")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OrganizationNotificationsController(IConfiguration configuration):OrganizationMvcController
{
    private IOrganizationNotifications Service=>HttpContext.RequestServices.GetRequiredService<IOrganizationNotifications>();
    private sealed record ChangeInput(IReadOnlyList<OrganizationNoticeChange> Changes);
    private IActionResult Failure(int status,string code,string detail){var p=new ProblemDetails{Status=status,Title="Notifications could not be processed.",Detail=detail};p.Extensions["code"]=code;p.Extensions["traceId"]=HttpContext.TraceIdentifier;return new ObjectResult(p){StatusCode=status,ContentTypes={"application/problem+json"}};}
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action,params string[] query)
    {if(string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool")))return Failure(503,"STORAGE_UNAVAILABLE","Storage is not configured.");try{if(Request.Query.Any(q=>!query.Contains(q.Key,StringComparer.Ordinal)||q.Value.Count!=1))throw new ResourceFailure(400,"VALIDATION_ERROR","Unexpected selectors.");return await action();}catch(ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}catch(DbUpdateConcurrencyException){return Failure(412,"CONFLICT","A notification changed. Reload.");}catch(Exception e)when(e is DbException or DbUpdateException){return Failure(503,"STORAGE_UNAVAILABLE","Persistence was not confirmed. Reload before retrying.");}}
    [HttpGet("/api/organizations/me/notifications"),HttpGet("/org/actions/organizations/me/notifications")]
    public Task<IActionResult> Get([FromQuery]int page=1,[FromQuery]int pageSize=100,CancellationToken ct=default)=>Execute(async()=>{if(page<1||page>100000||pageSize<1||pageSize>100)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid pagination.");return Ok(await Service.ListAsync(Owner,page,pageSize,ct));},"page","pageSize");
    [HttpPost("/api/organizations/me/notifications/actions"),HttpPost("/org/actions/organizations/me/notifications/actions"),RequestSizeLimit(65536)]
    public Task<IActionResult> Change([FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>Ok(new{items=await Service.ChangeAsync(Owner,ManagementController.Input<ChangeInput>(body).Changes,ct)}));
}
