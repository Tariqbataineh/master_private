using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Communication;

namespace Wusool.Web.Controllers.User;
using Wusool.Web.Controllers.Api;

[Authorize(Roles="User")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class SupportController(IConfiguration configuration):Wusool.Web.Controllers.User.UserMvcController
{
    private string Owner=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity is required.");
    private ISupportRequests Service=>HttpContext.RequestServices.GetRequiredService<ISupportRequests>();
    private IActionResult Failure(int status,string code,string detail)
    {
        var p=new ProblemDetails{Status=status,Title="Support operation could not be completed.",Detail=detail};p.Extensions["code"]=code;p.Extensions["traceId"]=HttpContext.TraceIdentifier;
        return new ObjectResult(p){StatusCode=status,ContentTypes={"application/problem+json"}};
    }
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action,params string[] query)
    {
        if(string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool")))return Failure(503,"STORAGE_UNAVAILABLE","Storage is not configured.");
        try{
            if(Request.Query.Any(q=>!query.Contains(q.Key,StringComparer.Ordinal)||q.Value.Count!=1))throw new ResourceFailure(400,"VALIDATION_ERROR","Unsupported or duplicate selector.");
            return await action();
        }
        catch(ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}
        catch(DbUpdateConcurrencyException){return Failure(412,"CONFLICT","Case changed; reload before retrying.");}
        catch(Exception e)when(e is DbException or DbUpdateException){return Failure(503,"STORAGE_UNAVAILABLE","Storage is unavailable. A request may have committed; retry the same command identifier to confirm.");}
    }
    [HttpGet("/api/users/me/support-requests"),HttpGet("/user/actions/support-requests")]
    public Task<IActionResult> List([FromQuery]int page=1,[FromQuery]int pageSize=50,CancellationToken ct=default)=>Execute(async()=>{
        if(page<1||page>100000||pageSize<1||pageSize>100)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid pagination.");
        return Ok(await Service.ListAsync(Owner,page,pageSize,ct));
    },"page","pageSize");
    [HttpGet("/api/users/me/support-requests/{id:guid}/messages"),HttpGet("/user/actions/support-requests/{id:guid}/messages")]
    public Task<IActionResult> Thread(Guid id,[FromQuery]int page=1,CancellationToken ct=default)=>Execute(async()=>{var result=await Service.ThreadAsync(Owner,id,page,ct);Response.Headers.ETag='"'+result.Request.Version.ToString("N")+'"';return Ok(result);},"page");
    private sealed record FollowUp(string Body);
    [HttpPost("/api/users/me/support-requests/{id:guid}/messages"),HttpPost("/user/actions/support-requests/{id:guid}/messages"),RequestSizeLimit(24576)]
    public Task<IActionResult> Reply(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Execute(async()=>{
        var input=ManagementController.Input<FollowUp>(body);
        if(!Guid.TryParseExact(Request.Headers["Idempotency-Key"].ToString(),"D",out var command)||command==Guid.Empty)throw new ResourceFailure(400,"VALIDATION_ERROR","An explicit unique Idempotency-Key is required.");
        var tag=Request.Headers.IfMatch.ToString();if(tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var expected))throw new ResourceFailure(428,"PRECONDITION_REQUIRED","An exact If-Match version is required.");
        var result=await Service.ReplyAsync(Owner,id,command,expected,input.Body,ct);Response.Headers.ETag='"'+result.Version.ToString("N")+'"';return Ok(result);
    });
    [HttpGet("/api/users/me/support-requests/{id:guid}"),HttpGet("/user/actions/support-requests/{id:guid}")]
    public Task<IActionResult> Get(Guid id,CancellationToken ct)=>Execute(async()=>{
        var value=await Service.GetAsync(Owner,id,ct);if(value is null)return Failure(404,"NOT_FOUND","Support request not found.");Response.Headers.ETag='"'+value.Version.ToString("N")+'"';return Ok(value);
    });
    [HttpPost("/api/users/me/support-requests"),HttpPost("/user/actions/support-requests")]
    [RequestSizeLimit(32768)]
    public Task<IActionResult> Create([FromBody] JsonElement body,CancellationToken ct)=>Execute(async()=>{
        var command=Request.Headers["Idempotency-Key"].ToString();
        if(!Guid.TryParseExact(command,"D",out var key)||key==Guid.Empty)throw new ResourceFailure(400,"VALIDATION_ERROR","An explicit unique Idempotency-Key is required.");
        if(body.ValueKind!=JsonValueKind.Object)throw new ResourceFailure(400,"VALIDATION_ERROR","Provide a support request object.");
        var fields=new Dictionary<string,string>(StringComparer.Ordinal);
        Guid? booking=null;var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var property in body.EnumerateObject()){if(!seen.Add(property.Name))throw new ResourceFailure(400,"VALIDATION_ERROR","Duplicate field.");if(property.Name=="bookingId"){if(property.Value.ValueKind!=JsonValueKind.String||!Guid.TryParse(property.Value.GetString(),out var b)||b==Guid.Empty)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid booking selector.");booking=b;continue;}var p=property;if(p.Name is not ("subject" or "description")||p.Value.ValueKind!=JsonValueKind.String||!fields.TryAdd(p.Name,p.Value.GetString()!))throw new ResourceFailure(400,"VALIDATION_ERROR","Only distinct subject and description text fields are accepted.");}
        if(fields.Count!=2)throw new ResourceFailure(400,"VALIDATION_ERROR","Subject and description are required.");
        var result=booking is Guid bookingId?await Service.CreateForBookingAsync(Owner,key,bookingId,fields["subject"],fields["description"],ct):await Service.CreateAsync(Owner,key,fields["subject"],fields["description"],ct);Response.Headers.ETag='"'+result.Version.ToString("N")+'"';return StatusCode(201,result);
    });
}
