using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Billing;
using Wusool.Application.Catalog;

namespace Wusool.Web.Controllers.Api;

[Authorize]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class SubscriptionController(IConfiguration configuration):ApiControllerBase
{
    private string Owner=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity is required.");
    private T Service<T>()where T:notnull=>HttpContext.RequestServices.GetRequiredService<T>();
    private IActionResult Failure(int status,string code,string detail)
    {
        var p=new ProblemDetails{Status=status,Title="Subscription operation could not be completed.",Detail=detail};p.Extensions["code"]=code;p.Extensions["traceId"]=HttpContext.TraceIdentifier;
        return new ObjectResult(p){StatusCode=status,ContentTypes={"application/problem+json"}};
    }
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action)
    {
        if(string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool")))return Failure(503,"STORAGE_UNAVAILABLE","Storage is not configured.");
        try{
            if(Request.Query.Count!=0)throw new ResourceFailure(400,"VALIDATION_ERROR","This endpoint accepts no query selectors.");
            return await action();
        }
        catch(ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}
        catch(DbUpdateConcurrencyException){return Failure(412,"CONFLICT","Subscription changed; reload before retrying.");}
        catch(Exception e)when(e is DbException or DbUpdateException){return Failure(503,"STORAGE_UNAVAILABLE","Storage is unavailable. Verify unconfirmed writes before retrying.");}
    }
    [Authorize(Roles="User,Organization")]
    [HttpGet("/api/organizations/me/access")]
    public Task<IActionResult> Access(CancellationToken ct)=>Execute(async()=>{
        var context=await Service<IOrganizationAccess>().ContextAsync(Owner,ct);
        if(context is null)return Failure(403,"REPRESENTATIVE_REQUIRED","A single active server membership is required.");
        var subscription=await Service<ISubscriptions>().CurrentAsync(context.OrganizationId,ct);
        var state=context.OrganizationStatus!="active"||context.ApprovalStatus!="approved"?"approval-required":subscription is null?"subscription-required":"ready";
        return Ok(new{state,membership=context,subscription});
    });
    [Authorize(Roles="Admin")]
    [HttpGet("/api/organizations/{id:guid}/enterprise-grant")]
    public Task<IActionResult> GetGrant(Guid id,CancellationToken ct)=>Execute(async()=>{
        var value=await Service<ISubscriptions>().GrantAsync(id,ct);if(value is null)return Failure(404,"NOT_FOUND","No enterprise grant exists.");
        Response.Headers.ETag='"'+value.Version.ToString("N")+'"';return Ok(value);
    });
    [Authorize(Roles="Admin")]
    [HttpGet("/api/organizations/{id:guid}/subscription")]
    public Task<IActionResult> Get(Guid id,CancellationToken ct)=>Execute(async()=>{
        var value=await Service<ISubscriptions>().CurrentAsync(id,ct);if(value is null)return Failure(404,"NOT_FOUND","No currently active subscription exists.");
        Response.Headers.ETag='"'+value.Version.ToString("N")+'"';return Ok(value);
    });
    private static Dictionary<string,JsonElement> Exact(JsonElement body,params string[] keys)
    {
        if(body.ValueKind!=JsonValueKind.Object)throw new ResourceFailure(400,"VALIDATION_ERROR","Expected a JSON object.");
        var fields=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(var p in body.EnumerateObject())if(!keys.Contains(p.Name,StringComparer.Ordinal)||!fields.TryAdd(p.Name,p.Value))throw new ResourceFailure(400,"VALIDATION_ERROR","Unknown or duplicate property.");
        if(keys.Any(k=>!fields.ContainsKey(k)))throw new ResourceFailure(400,"VALIDATION_ERROR","Every grant field must be explicit.");return fields;
    }
    private static EnterpriseGrant Grant(Guid id,JsonElement body)
    {
        var f=Exact(body,"reason","startDate","endDate","nonExpiring","entitlements");
        var e=Exact(f["entitlements"],"branches","organizationUsers","aiAnalysesPerMonth","serviceManagement","bookingManagement","queueManagement","accessibilityEvidence","reporting","auditHistory");
        static int Number(JsonElement v)=>v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)?n:throw new ResourceFailure(400,"VALIDATION_ERROR","Integer limits are required.");
        static bool Flag(JsonElement v)=>v.ValueKind switch{JsonValueKind.True=>true,JsonValueKind.False=>false,_=>throw new ResourceFailure(400,"VALIDATION_ERROR","Explicit boolean values are required.")};
        static DateTimeOffset Date(JsonElement v)=>v.ValueKind==JsonValueKind.String&&v.TryGetDateTimeOffset(out var d)?d:throw new ResourceFailure(400,"VALIDATION_ERROR","Explicit ISO date/time values are required.");
        var reason=f["reason"].ValueKind==JsonValueKind.String?f["reason"].GetString()!:throw new ResourceFailure(400,"VALIDATION_ERROR","A reason is required.");
        return new(id,reason,Date(f["startDate"]),f["endDate"].ValueKind==JsonValueKind.Null?null:Date(f["endDate"]),Flag(f["nonExpiring"]),new(Number(e["branches"]),Number(e["organizationUsers"]),Number(e["aiAnalysesPerMonth"]),Flag(e["serviceManagement"]),Flag(e["bookingManagement"]),Flag(e["queueManagement"]),Flag(e["accessibilityEvidence"]),Flag(e["reporting"]),Flag(e["auditHistory"])));
    }
    [Authorize(Roles="Admin")]
    [HttpPost("/api/organizations/{id:guid}/enterprise-grant")]
    [RequestSizeLimit(16384)]
    public Task<IActionResult> GrantEnterprise(Guid id,JsonElement body,CancellationToken ct)=>Execute(async()=>{
        bool create;Guid? expected=null;
        if(Request.Headers.IfNoneMatch.ToString()=="*"&&Request.Headers.IfMatch.Count==0)create=true;
        else{
            create=false;var tag=Request.Headers.IfMatch.ToString();
            if(tag.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Explicit creation or an existing strong grant ETag is required.");
            if(Request.Headers.IfNoneMatch.Count!=0||tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var v))throw new ResourceFailure(400,"VALIDATION_ERROR","Provide a single strong If-Match ETag.");expected=v;
        }
        var result=await Service<ISubscriptions>().GrantAsync(Owner,Grant(id,body),create,expected,ct);Response.Headers.ETag='"'+result.Version.ToString("N")+'"';return StatusCode(create?201:200,result);
    });
}
