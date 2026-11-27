using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;

namespace Wusool.Web.Controllers.User;
using Wusool.Web.Controllers.Api;

[Authorize(Roles="User")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AccessibilityPreferencesController(IConfiguration configuration):Wusool.Web.Controllers.User.UserMvcController
{
    private IAccessibilityPreferences Service=>HttpContext.RequestServices.GetRequiredService<IAccessibilityPreferences>();
    private string Owner=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity is required.");
    private IActionResult Failure(int status,string code,string detail)
    {
        var p=new ProblemDetails{Status=status,Title="Preferences operation could not be completed.",Detail=detail};p.Extensions["code"]=code;p.Extensions["traceId"]=HttpContext.TraceIdentifier;
        return new ObjectResult(p){StatusCode=status,ContentTypes={"application/problem+json"}};
    }
    private IActionResult Result(AccessibilityData value)
    {if(value.Version is Guid v)Response.Headers.ETag='"'+v.ToString("N")+'"';return Ok(value);}
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action)
    {
        if(string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool")))return Failure(503,"STORAGE_UNAVAILABLE","Storage is not configured.");
        try{if(Request.Query.Count!=0)throw new ResourceFailure(400,"VALIDATION_ERROR","Self preferences accept no query selectors.");return await action();}
        catch(ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}
        catch(DbUpdateConcurrencyException){return Failure(412,"CONFLICT","Preferences changed; reload.");}
        catch(Exception e)when(e is DbException or DbUpdateException){return Failure(503,"STORAGE_UNAVAILABLE","Storage is unavailable. Reload to verify an unconfirmed save.");}
    }
    [HttpGet("/api/users/me/accessibility-preferences"),HttpGet("/user/actions/accessibility-preferences")]
    public Task<IActionResult> Get(CancellationToken ct)=>Execute(async()=>Result(await Service.GetAsync(Owner,ct)));
    [HttpPut("/api/users/me/accessibility-preferences"),HttpPut("/user/actions/accessibility-preferences"),HttpPost("/user/actions/accessibility-preferences/save")]
    [RequestSizeLimit(4096)]
    public Task<IActionResult> Put([FromBody] JsonElement body,CancellationToken ct)=>Execute(async()=>{
        if(body.ValueKind!=JsonValueKind.Object)throw new ResourceFailure(400,"VALIDATION_ERROR","Provide a preferences object.");
        var fields=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(var p in body.EnumerateObject())if(p.Name is not("size" or "contrast" or "motion" or "focus" or "magnify")||!fields.TryAdd(p.Name,p.Value))throw new ResourceFailure(400,"VALIDATION_ERROR","Unknown or duplicate preference.");
        if(fields.Count!=5||fields["size"].ValueKind!=JsonValueKind.String)throw new ResourceFailure(400,"VALIDATION_ERROR","All five preferences must be explicit.");
        bool Flag(string name)=>fields[name].ValueKind switch{JsonValueKind.True=>true,JsonValueKind.False=>false,_=>throw new ResourceFailure(400,"VALIDATION_ERROR","Preference switches must be boolean.")};
        bool create=Request.Headers.IfNoneMatch.ToString()=="*"&&Request.Headers.IfMatch.Count==0;Guid? version=null;
        if(!create){var tag=Request.Headers.IfMatch.ToString();if(tag.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Explicit first creation or an existing ETag is required.");
            if(Request.Headers.IfNoneMatch.Count!=0||tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var v))throw new ResourceFailure(400,"VALIDATION_ERROR","A strong preferences ETag is required.");version=v;}
        return Result(await Service.SaveAsync(Owner,new(fields["size"].GetString()!,Flag("contrast"),Flag("motion"),Flag("focus"),Flag("magnify")),create,version,ct));
    });
}
