using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
namespace Wusool.Web.Controllers.User;
[Authorize(Roles="User"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserResourcesController(IConfiguration configuration):UserMvcController
{
    private string Owner=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity is required.");
    private T Service<T>() where T:notnull=>HttpContext.RequestServices.GetRequiredService<T>();
    private IActionResult Failure(int status,string code,string detail)
    {
        var p=new ProblemDetails{Status=status,Title="Resource operation could not be completed.",Detail=detail};
        p.Extensions["code"]=code;p.Extensions["traceId"]=HttpContext.TraceIdentifier;
        return new ObjectResult(p){StatusCode=status,ContentTypes={"application/problem+json"}};
    }
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action,params string[] query)
    {
        if(string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool")))return Failure(503,"STORAGE_UNAVAILABLE","Server storage is not configured.");
        try{
            if(Request.Query.Any(q=>!query.Contains(q.Key,StringComparer.Ordinal)||q.Value.Count!=1))throw new ResourceFailure(400,"VALIDATION_ERROR","Unsupported or duplicate query parameter.");
            return await action();
        }
        catch(ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}
        catch(DbUpdateConcurrencyException){return Failure(412,"CONFLICT","The resource changed. Reload before retrying.");}
        catch(Exception e)when(e is DbException or DbUpdateException){return Failure(503,"STORAGE_UNAVAILABLE","Persistence is unavailable. An unconfirmed write must not be treated as successful.");}
    }
    private static void Page(int page,int pageSize)
    {if(page<1||page>100000||pageSize<1||pageSize>100)throw new ResourceFailure(400,"VALIDATION_ERROR","Page must be 1–100000 and pageSize 1–100.");}
    private void NoBody()
    {if(Request.ContentLength is >0||Request.Headers.ContainsKey("Transfer-Encoding"))throw new ResourceFailure(400,"VALIDATION_ERROR","This command accepts no body or owner selector.");}
    private Guid Expected()
    {
        var tag=Request.Headers.IfMatch.ToString();
        if(tag.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Load the resource before changing it.");
        if(tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var id))throw new ResourceFailure(400,"VALIDATION_ERROR","A single strong ETag is required.");
        return id;
    }
    [HttpGet("/user/actions/places")]
    public Task<IActionResult> Places([FromQuery]string? search=null,[FromQuery]int page=1,[FromQuery]int pageSize=50,CancellationToken ct=default)=>Execute(async()=>{
        Page(page,pageSize);if(search?.Length>200)throw new ResourceFailure(400,"VALIDATION_ERROR","Search is too long.");
        return Ok(await Service<ICatalogReader>().PlacesAsync(search,page,pageSize,ct));
    },"search","page","pageSize");
    [HttpGet("/user/actions/places/{id:guid}")]
    public Task<IActionResult> Place(Guid id,CancellationToken ct)=>Execute(async()=>{
        var place=await Service<ICatalogReader>().PlaceAsync(id,ct);return place is null?Failure(404,"NOT_FOUND","Published place not found."):Ok(place);
    });
    [HttpGet("/user/actions/organizations")]
    public Task<IActionResult> Organizations([FromQuery]int page=1,[FromQuery]int pageSize=50,CancellationToken ct=default)=>Execute(async()=>{
        Page(page,pageSize);return Ok(await Service<ICatalogReader>().OrganizationsAsync(page,pageSize,ct));
    },"page","pageSize");
    [Authorize(Roles="User"),HttpGet("/user/actions/saved-places")]
    public Task<IActionResult> Saved(CancellationToken ct)=>Execute(async()=>Ok(new{savedPlaces=(await Service<IUserResources>().SavedAsync(Owner,ct)).Items}));
    [Authorize(Roles="User"),HttpPut("/user/actions/saved-places/{id:guid}"),HttpPost("/user/actions/saved-places/{id:guid}/save")]
    public Task<IActionResult> SavePlace(Guid id,CancellationToken ct)=>SetSaved(id,true,ct);
    [Authorize(Roles="User"),HttpDelete("/user/actions/saved-places/{id:guid}"),HttpPost("/user/actions/saved-places/{id:guid}/delete")]
    public Task<IActionResult> UnsavePlace(Guid id,CancellationToken ct)=>SetSaved(id,false,ct);
    private Task<IActionResult> SetSaved(Guid id,bool value,CancellationToken ct)=>Execute(async()=>{
        NoBody();return Ok(new{savedPlaces=(await Service<IUserResources>().SetSavedAsync(Owner,id,value,ct)).Items});
    });
    [Authorize(Roles="User"),HttpGet("/user/actions/notifications")]
    public Task<IActionResult> Notifications([FromQuery]int page=1,[FromQuery]int pageSize=50,CancellationToken ct=default)=>Execute(async()=>{
        Page(page,pageSize);return Ok(await Service<IUserResources>().NotificationsAsync(Owner,page,pageSize,ct));
    },"page","pageSize");
    [Authorize(Roles="User"),HttpPost("/user/actions/notifications/{id:guid}/read")]
    public Task<IActionResult> ReadNotification(Guid id,CancellationToken ct)=>Execute(async()=>{
        NoBody();var result=await Service<IUserResources>().ReadNotificationAsync(Owner,id,Expected(),ct);Response.Headers.ETag='"'+result.Version.ToString("N")+'"';return Ok(result);
    });
}
