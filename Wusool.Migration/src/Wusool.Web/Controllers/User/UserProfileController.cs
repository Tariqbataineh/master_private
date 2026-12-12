using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Profiles;
using Wusool.Infrastructure.Profiles;

namespace Wusool.Web.Controllers.User;
using Wusool.Web.Controllers.Api;

[Authorize(Roles="User")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserProfileController(IConfiguration configuration,ILogger<UserProfileController> logger) : Wusool.Web.Controllers.User.UserMvcController
{
    private IUserProfileService Service=>HttpContext.RequestServices.GetRequiredService<IUserProfileService>();
    private string Owner=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ProfileFailure(401,"UNAUTHENTICATED","Server identity is unavailable.");
    private bool Configured=>!string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool"));
    private IActionResult Failure(int status,string code,string message)
    {
        var p=new ProblemDetails{Status=status,Title="Profile operation could not be completed.",Detail=message};p.Extensions["code"]=code;p.Extensions["traceId"]=HttpContext.TraceIdentifier;
        return new ObjectResult(p){StatusCode=status,ContentTypes={"application/problem+json"}};
    }
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> operation)
    {
        if(!Configured)return Failure(503,"PROFILE_UNAVAILABLE","Profile storage is not configured.");
        try
        {
            if(Request.Query.Count!=0)throw new ProfileFailure(400,"VALIDATION_ERROR","Self-profile endpoints do not accept identity or selection query parameters.");
            return await operation();
        }
        catch(ProfileFailure e){return Failure(e.Status,e.Code,e.Message);}
        catch(BadHttpRequestException e)when(e.StatusCode==413){return Failure(413,"FILE_TOO_LARGE","The request exceeds its permitted size.");}
        catch(Exception e)when(e is DbUpdateException or System.Data.Common.DbException or IOException or UnauthorizedAccessException)
        {logger.LogWarning("Profile persistence operation unavailable ({Category})",e.GetType().Name);return Failure(503,"PROFILE_UNAVAILABLE","Profile or private file storage is unavailable. Do not assume an unconfirmed write succeeded; reload before retrying.");}
    }
    private Guid Expected()
    {
        var tag=Request.Headers.IfMatch;
        if(tag.Count==0)throw new ProfileFailure(428,"PRECONDITION_REQUIRED","Load the profile before changing it.");
        var value=tag.ToString();
        if(value.Length!=34||value[0]!='"'||value[^1]!='"'||!Guid.TryParseExact(value[1..^1],"N",out var version))throw new ProfileFailure(400,"VALIDATION_ERROR","A single strong profile ETag is required.");
        return version;
    }
    private IActionResult Profile(VersionedProfile value,int status=200)
    {Response.Headers.ETag='"'+value.Version.ToString("N")+'"';return StatusCode(status,value.Data);}
    private static Dictionary<string,string?> Fields([FromBody] JsonElement body)
    {
        if(body.ValueKind!=JsonValueKind.Object)throw new ProfileFailure(400,"VALIDATION_ERROR","Provide a profile JSON object.");
        var result=new Dictionary<string,string?>(StringComparer.Ordinal);var top=new HashSet<string>(StringComparer.Ordinal);
        void Add(string key,JsonElement value)
        {
            if(value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)||!result.TryAdd(key,value.ValueKind==JsonValueKind.Null?null:value.GetString()))throw new ProfileFailure(400,"VALIDATION_ERROR","Profile fields must be distinct text or null values.");
        }
        foreach(var property in body.EnumerateObject())
        {
            if(!top.Add(property.Name))throw new ProfileFailure(400,"VALIDATION_ERROR","Duplicate profile properties are not allowed.");
            if(property.Name is "name" or "phone")Add(property.Name,property.Value);
            else if(property.Name=="career"&&property.Value.ValueKind==JsonValueKind.Object)
                foreach(var field in property.Value.EnumerateObject())
                {if(!UserProfileService.CareerFields.ContainsKey(field.Name))throw new ProfileFailure(400,"VALIDATION_ERROR","Unsupported career property.");Add(field.Name,field.Value);}
            else throw new ProfileFailure(400,"VALIDATION_ERROR","Only name, contact phone and confirmed career fields can be saved. Email changes require a verified Identity workflow.");
        }
        return result;
    }
    [HttpGet("/api/users/me/profile"),HttpGet("/user/actions/profile")]
    public Task<IActionResult> Get(CancellationToken ct)=>Execute(async()=>{
        var value=await Service.GetAsync(Owner,ct);return value is null?Failure(404,"PROFILE_NOT_FOUND","No saved profile exists. Create your own profile explicitly."):Profile(value);
    });
    [HttpPost("/api/users/me/profile"),HttpPost("/user/actions/profile")]
    [RequestSizeLimit(1048576)]
    public Task<IActionResult> Create([FromBody] JsonElement body,CancellationToken ct)=>Execute(async()=>{
        if(Request.Headers.IfNoneMatch.Count==0)throw new ProfileFailure(428,"PRECONDITION_REQUIRED","First creation requires If-None-Match: *.");
        if(Request.Headers.IfNoneMatch.ToString()!="*")throw new ProfileFailure(400,"VALIDATION_ERROR","First creation requires a single If-None-Match: * value.");
        return Profile(await Service.SaveAsync(Owner,true,null,Fields(body),ct),201);
    });
    [HttpPatch("/api/users/me/profile"),HttpPatch("/user/actions/profile"),HttpPost("/user/actions/profile/edit")]
    [RequestSizeLimit(1048576)]
    public Task<IActionResult> Patch([FromBody] JsonElement body,CancellationToken ct)=>Execute(async()=>Profile(await Service.SaveAsync(Owner,false,Expected(),Fields(body),ct)));
    [HttpPut("/api/users/me/profile/cv"),HttpPut("/user/actions/profile/cv"),HttpPost("/user/actions/profile/cv/save")]
    [RequestSizeLimit(CvContent.MaximumBytes+65536)]
    [RequestFormLimits(MultipartBodyLengthLimit=CvContent.MaximumBytes+65536)]
    public Task<IActionResult> Upload(CancellationToken ct)=>Execute(async()=>{
        var version=Expected();
        if(!Request.HasFormContentType)throw new ProfileFailure(415,"INVALID_FILE","Use multipart/form-data with one CV file.");
        IFormCollection form;
        try{form=await Request.ReadFormAsync(ct);}catch(InvalidDataException){throw new ProfileFailure(413,"FILE_TOO_LARGE","The multipart CV request exceeds its limit or is invalid.");}
        if(form.Count!=0||form.Files.Count!=1||form.Files[0].Name!="file")throw new ProfileFailure(400,"VALIDATION_ERROR","Upload exactly one file; owner IDs and metadata are not accepted.");
        var file=form.Files[0];if(file.Length>CvContent.MaximumBytes)throw new ProfileFailure(413,"FILE_TOO_LARGE","The CV exceeds 8 MiB.");
        using var buffer=new MemoryStream();await file.CopyToAsync(buffer,ct);
        return Profile(await Service.UploadAsync(Owner,version,new(file.FileName,file.ContentType,buffer.ToArray()),ct));
    });
    [HttpGet("/api/users/me/profile/cv"),HttpGet("/user/actions/profile/cv")]
    public Task<IActionResult> Cv(CancellationToken ct)=>Execute(async()=>{
        var value=await Service.GetCvAsync(Owner,ct);
        if(value.Data is null)return Failure(404,"CV_NOT_FOUND","No CV is attached.");
        Response.Headers.ETag='"'+value.Version.ToString("N")+'"';return Ok(value.Data);
    });
    [HttpGet("/api/users/me/profile/cv/download"),HttpGet("/user/actions/profile/cv/download")]
    public Task<IActionResult> Download(CancellationToken ct)=>Execute(async()=>{
        var file=await Service.DownloadAsync(Owner,Request.Headers.IfMatch.Count==0?null:Expected(),ct);return File(file.Bytes,file.Metadata.Type,file.Metadata.Name);
    });
}
