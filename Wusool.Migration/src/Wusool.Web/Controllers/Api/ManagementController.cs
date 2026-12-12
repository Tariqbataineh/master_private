using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;

namespace Wusool.Web.Controllers.Api;

[Authorize(Roles="Organization,Admin")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class ManagementController(IConfiguration configuration):ApiControllerBase
{
    private ICatalogManagement Service=>HttpContext.RequestServices.GetRequiredService<ICatalogManagement>();
    private ManagementActor Actor=>new(User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity is unavailable."),User.IsInRole("Admin"));
    private static readonly JsonSerializerOptions InputOptions=new(JsonSerializerDefaults.Web){PropertyNameCaseInsensitive=false,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,RespectNullableAnnotations=true,RespectRequiredConstructorParameters=true};
    internal static T Input<T>(JsonElement value)
    {
        static void Distinct(JsonElement v){if(v.ValueKind==JsonValueKind.Object){var seen=new HashSet<string>(StringComparer.Ordinal);foreach(var p in v.EnumerateObject()){if(!seen.Add(p.Name))throw new ResourceFailure(400,"VALIDATION_ERROR","Duplicate properties are not accepted.");Distinct(p.Value);}}else if(v.ValueKind==JsonValueKind.Array)foreach(var item in v.EnumerateArray())Distinct(item);}
        Distinct(value);try{return value.Deserialize<T>(InputOptions)??throw new JsonException();}catch(JsonException){throw new ResourceFailure(400,"VALIDATION_ERROR","The supplied fields do not match this command. Owner, role, status and version fields cannot be mass assigned.");}
    }
    private IActionResult Failure(int status,string code,string detail)
    {var p=new ProblemDetails{Status=status,Title="Management operation could not be completed.",Detail=detail};p.Extensions["code"]=code;p.Extensions["traceId"]=HttpContext.TraceIdentifier;return new ObjectResult(p){StatusCode=status,ContentTypes={"application/problem+json"}};}
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> operation,params string[] query)
    {
        if(string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool")))return Failure(503,"STORAGE_UNAVAILABLE","Server storage is not configured.");
        try{if(Request.Query.Any(q=>!query.Contains(q.Key,StringComparer.Ordinal)||q.Value.Count!=1))throw new ResourceFailure(400,"VALIDATION_ERROR","Unsupported or duplicate selectors.");return await operation();}
        catch(ResourceFailure e){return Failure(e.Status,e.Code,e.Message);}
        catch(DbUpdateConcurrencyException){return Failure(412,"CONFLICT","The resource changed. Reload before retrying.");}
        catch(Exception e)when(e is DbException or DbUpdateException){return Failure(503,"STORAGE_UNAVAILABLE","Storage is unavailable; reload to verify any unconfirmed write.");}
    }
    private Guid Expected()
    {var tag=Request.Headers.IfMatch.ToString();if(tag.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Load the resource before changing it.");if(tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var id))throw new ResourceFailure(400,"VALIDATION_ERROR","A single strong ETag is required.");return id;}
    private Guid CreationKey(){if(!Guid.TryParseExact(Request.Headers["Idempotency-Key"].ToString(),"D",out var key)||key==Guid.Empty)throw new ResourceFailure(400,"IDEMPOTENCY_REQUIRED","An Idempotency-Key is required for creation.");return key;}
    private void Creating(){if(Request.Headers.IfNoneMatch.ToString()!="*"||Request.Headers.IfMatch.Count!=0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Explicit creation requires If-None-Match: *.");}
    private IActionResult Versioned<T>(T value,Guid version,int status=200){Response.Headers.ETag='"'+version.ToString("N")+'"';return StatusCode(status,value);}
    private async Task<Guid> Organization(CancellationToken ct)=>(await HttpContext.RequestServices.GetRequiredService<IOrganizationAccess>().ContextAsync(Actor.UserId,ct))?.OrganizationId??throw new ResourceFailure(403,"REPRESENTATIVE_REQUIRED","A single active server membership is required.");
    [Authorize(Roles="Admin"),HttpGet("/api/admin/organizations")]
    public Task<IActionResult> Organizations([FromQuery]int page=1,[FromQuery]int pageSize=100,CancellationToken ct=default)=>Execute(async()=>{if(page<1||page>100000||pageSize<1||pageSize>100)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid pagination.");return Ok(await Service.OrganizationsAsync(Actor,page,pageSize,ct));},"page","pageSize");
    [Authorize(Roles="Admin"),HttpGet("/api/admin/assignable-accounts")]
    public Task<IActionResult> Accounts([FromQuery]int page=1,[FromQuery]int pageSize=100,CancellationToken ct=default)=>Execute(async()=>{if(page<1||page>100000||pageSize<1||pageSize>100)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid pagination.");return Ok(await Service.AccountsAsync(Actor,page,pageSize,ct));},"page","pageSize");
    [Authorize(Roles="Admin"),HttpGet("/api/admin/subscriptions")]
    public Task<IActionResult> Subscriptions([FromQuery]int page=1,[FromQuery]int pageSize=100,CancellationToken ct=default)=>Execute(async()=>{if(page<1||page>100000||pageSize<1||pageSize>100)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid pagination.");return Ok(await HttpContext.RequestServices.GetRequiredService<Wusool.Application.Billing.ISubscriptions>().ListAsync(Actor,page,pageSize,ct));},"page","pageSize");
    [Authorize(Roles="Admin"),HttpGet("/api/admin/memberships")]
    public Task<IActionResult> Memberships([FromQuery]int page=1,[FromQuery]int pageSize=100,CancellationToken ct=default)=>Execute(async()=>{if(page<1||page>100000||pageSize<1||pageSize>100)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid pagination.");return Ok(await Service.AllMembersAsync(Actor,page,pageSize,ct));},"page","pageSize");
    [Authorize(Roles="Admin"),HttpPost("/api/admin/organizations"),RequestSizeLimit(65536)]
    public Task<IActionResult> CreateOrganization(JsonElement body,CancellationToken ct)=>Execute(async()=>{Creating();var value=await Service.SaveOrganizationAsync(Actor,null,null,Input<OrganizationEdit>(body),CreationKey(),ct);return Versioned(value,value.Version,201);});
    [HttpGet("/api/organizations/{id:guid}")]
    public Task<IActionResult> GetOrganization(Guid id,CancellationToken ct)=>Execute(async()=>{var value=await Service.OrganizationAsync(Actor,id,ct);return Versioned(value,value.Version);});
    [Authorize(Roles="Organization"),HttpGet("/api/organizations/me")]
    public Task<IActionResult> Me(CancellationToken ct)=>Execute(async()=>{var value=await Service.OrganizationAsync(Actor,await Organization(ct),ct);return Versioned(value,value.Version);});
    [Authorize(Roles="Admin"),HttpPut("/api/organizations/{id:guid}"),RequestSizeLimit(65536)]
    public Task<IActionResult> PutOrganization(Guid id,JsonElement body,CancellationToken ct)=>Execute(async()=>{var value=await Service.SaveOrganizationAsync(Actor,id,Expected(),Input<OrganizationEdit>(body),null,ct);return Versioned(value,value.Version);});
    private sealed record Decision(string Status,string ApprovalStatus,string Reason);
    private sealed record Reason(string Value);
    [Authorize(Roles="Admin"),HttpPost("/api/admin/organizations/{id:guid}/review"),RequestSizeLimit(8192)]
    public Task<IActionResult> Review(Guid id,JsonElement body,CancellationToken ct)=>Execute(async()=>{var input=Input<Decision>(body);var value=await Service.ReviewOrganizationAsync(Actor,id,Expected(),input.Status,input.ApprovalStatus,input.Reason,ct);return Versioned(value,value.Version);});
    [Authorize(Roles="Admin"),HttpPost("/api/admin/organizations/{id:guid}/archive"),RequestSizeLimit(8192)]
    public Task<IActionResult> Archive(Guid id,JsonElement body,CancellationToken ct)=>Execute(async()=>{await Service.ArchiveOrganizationAsync(Actor,id,Expected(),Input<Reason>(body).Value,ct);return NoContent();});
    [Authorize(Roles="Admin"),HttpGet("/api/organizations/{id:guid}/representatives")]
    public Task<IActionResult> Members(Guid id,CancellationToken ct)=>Execute(async()=>Ok(new{items=await Service.MembersAsync(Actor,id,ct)}));
    [Authorize(Roles="Admin"),HttpPost("/api/organizations/{id:guid}/representatives"),RequestSizeLimit(65536)]
    public Task<IActionResult> Assign(Guid id,JsonElement body,CancellationToken ct)=>Execute(async()=>{var create=Request.Headers.IfNoneMatch.ToString()=="*";if(create)Creating();var value=await Service.AssignAsync(Actor,id,create?null:Expected(),create,Input<RepresentativeEdit>(body),ct);return Versioned(value,value.Version,create?201:200);});
    [Authorize(Roles="Admin"),HttpPost("/api/organizations/{id:guid}/representatives/{membership:guid}/revoke"),RequestSizeLimit(8192)]
    public Task<IActionResult> Revoke(Guid id,Guid membership,JsonElement body,CancellationToken ct)=>Execute(async()=>{await Service.RevokeAsync(Actor,id,membership,Expected(),Input<Reason>(body).Value,ct);return NoContent();});
    [Authorize(Roles="Organization"),HttpGet("/api/organizations/me/branches")]
    public Task<IActionResult> OwnBranches(CancellationToken ct)=>Execute(async()=>Ok(new{items=await Service.BranchesAsync(Actor,await Organization(ct),ct)}));
    [Authorize(Roles="Admin"),HttpGet("/api/admin/branches")]
    public Task<IActionResult> AllBranches([FromQuery]int page=1,[FromQuery]int pageSize=100,CancellationToken ct=default)=>Execute(async()=>{if(page<1||page>100000||pageSize<1||pageSize>100)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid pagination.");return Ok(await Service.AllBranchesAsync(Actor,page,pageSize,ct));},"page","pageSize");
    [Authorize(Roles="Admin"),HttpGet("/api/admin/organizations/{id:guid}/branches")]
    public Task<IActionResult> Branches(Guid id,CancellationToken ct)=>Execute(async()=>Ok(new{items=await Service.BranchesAsync(Actor,id,ct)}));
    [HttpGet("/api/branches/{id:guid}")]
    public Task<IActionResult> Branch(Guid id,CancellationToken ct)=>Execute(async()=>{var value=await Service.BranchAsync(Actor,id,ct);return Versioned(value,value.Version);});
    [Authorize(Roles="Organization"),HttpPost("/api/organizations/me/branches"),RequestSizeLimit(65536)]
    public Task<IActionResult> CreateBranch(JsonElement body,CancellationToken ct)=>Execute(async()=>{Creating();var value=await Service.SaveBranchAsync(Actor,await Organization(ct),null,null,Input<BranchEdit>(body),CreationKey(),ct);await EvaluateReadiness(value.Id,ct);return Versioned(value,value.Version,201);});
    [Authorize(Roles="Admin"),HttpPost("/api/admin/organizations/{id:guid}/branches"),RequestSizeLimit(65536)]
    public Task<IActionResult> CreateAdminBranch(Guid id,JsonElement body,CancellationToken ct)=>Execute(async()=>{Creating();var value=await Service.SaveBranchAsync(Actor,id,null,null,Input<BranchEdit>(body),CreationKey(),ct);await EvaluateReadiness(value.Id,ct);return Versioned(value,value.Version,201);});
    [HttpPut("/api/branches/{id:guid}"),RequestSizeLimit(65536)]
    public Task<IActionResult> PutBranch(Guid id,JsonElement body,CancellationToken ct)=>Execute(async()=>{var version=Expected();var prior=await Service.BranchAsync(Actor,id,ct);var value=await Service.SaveBranchAsync(Actor,prior.OrganizationId,id,version,Input<BranchEdit>(body),null,ct);await EvaluateReadiness(id,ct);return Versioned(value,value.Version);});
    private async Task EvaluateReadiness(Guid id,CancellationToken ct){var value=await HttpContext.RequestServices.GetRequiredService<Wusool.Web.AI.BranchReadiness>().Calculate(id,ct);Response.Headers["X-Wusool-Readiness-Fingerprint"]=value.Fingerprint;if(value.Score.HasValue)Response.Headers["X-Wusool-Readiness-Score"]=value.Score.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);}
    [HttpDelete("/api/branches/{id:guid}")]
    public Task<IActionResult> DeleteBranch(Guid id,CancellationToken ct)=>Execute(async()=>{if(Request.ContentLength is >0||Request.Headers.ContainsKey("Transfer-Encoding"))throw new ResourceFailure(400,"VALIDATION_ERROR","This command does not accept a body.");await Service.DeleteDraftAsync(Actor,id,Expected(),ct);return NoContent();});
}
