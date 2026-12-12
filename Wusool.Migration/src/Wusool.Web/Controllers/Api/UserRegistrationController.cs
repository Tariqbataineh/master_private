using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Web.Configuration;

namespace Wusool.Web.Controllers.Api;

[AllowAnonymous]
[EnableRateLimiting("user-registration")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserRegistrationController(UserRegistrationIntegration integration,IConfiguration configuration,IWebHostEnvironment environment):ApiControllerBase
{
    private IActionResult Failure(int status,string code,string detail)
    {
        var p=new ProblemDetails{Status=status,Title="Registration could not be completed.",Detail=detail};p.Extensions["code"]=code;p.Extensions["traceId"]=HttpContext.TraceIdentifier;
        return new ObjectResult(p){StatusCode=status,ContentTypes={"application/problem+json"}};
    }
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> operation)
    {
        if((!integration.Enabled&&!AccountFrontend.Enabled(environment,configuration))||string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool")))return Failure(503,"REGISTRATION_UNAVAILABLE","Server registration is not enabled or configured.");
        try{if(Request.Query.Count!=0)throw new ResourceFailure(400,"VALIDATION_ERROR","Query selectors are not accepted.");return await operation();}
        catch(ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}
        catch(Exception e)when(e is DbException or DbUpdateException or IOException){return Failure(503,"REGISTRATION_UNAVAILABLE","Registration persistence could not be confirmed. Retry the same information; no browser-local account was created.");}
    }
    private static Dictionary<string,JsonElement> Fields(JsonElement body,params string[] allowed)
    {
        if(body.ValueKind!=JsonValueKind.Object)throw new ResourceFailure(400,"VALIDATION_ERROR","A registration object is required.");
        var fields=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(var p in body.EnumerateObject())if(!allowed.Contains(p.Name,StringComparer.Ordinal)||!fields.TryAdd(p.Name,p.Value))throw new ResourceFailure(400,"VALIDATION_ERROR","Unknown or duplicate registration property.");
        if(allowed.Where(k=>k!="dynamicForm").Any(k=>!fields.ContainsKey(k)))throw new ResourceFailure(400,"VALIDATION_ERROR","All registration properties must be supplied.");return fields;
    }
    private static string Text(Dictionary<string,JsonElement> fields,string key)=>fields[key].ValueKind==JsonValueKind.String?fields[key].GetString()!:throw new ResourceFailure(400,"VALIDATION_ERROR","Text fields are required.");
    [HttpPost("/api/auth/register"),RequestSizeLimit(16384)]
    public Task<IActionResult> Register(JsonElement body,CancellationToken ct)=>Execute(async()=>{
        var f=Fields(body,"name","phone","email","password","confirmPassword","terms","dynamicForm");
        if(f["terms"].ValueKind!=JsonValueKind.True)throw new ResourceFailure(400,"VALIDATION_ERROR","Terms acceptance is required.");
        var consent=SHA256.HashData(await System.IO.File.ReadAllBytesAsync(Path.Combine(environment.ContentRootPath,"Views/Public/register.cshtml"),ct));
        await HttpContext.RequestServices.GetRequiredService<IUserRegistration>().RegisterAsync(new(Text(f,"name"),Text(f,"phone"),Text(f,"email"),Text(f,"password"),Text(f,"confirmPassword"),true),consent,ct);
        return Accepted(value:new{state="email-confirmation-required",delivery="accepted-by-smtp"});
    });
    [HttpPost("/api/auth/confirm-email"),RequestSizeLimit(16384)]
    public Task<IActionResult> Confirm(JsonElement body,CancellationToken ct)=>Execute(async()=>{
        var f=Fields(body,"userId","token");await HttpContext.RequestServices.GetRequiredService<IUserRegistration>().ConfirmAsync(Text(f,"userId"),Text(f,"token"),ct);return NoContent();
    });
}
