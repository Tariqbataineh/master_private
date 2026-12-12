using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
namespace Wusool.Web.Controllers.User;
using Wusool.Web.Controllers.Api;
[Authorize(Roles="User"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserMediaController(IUserMedia media):Wusool.Web.Controllers.User.UserMvcController
{
 string Owner=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity required.");
 async Task<IActionResult> Run(Func<Task<IActionResult>> action){try{return await action();}catch(ResourceFailure e){return Fail(e.Status,e.Code,e.Message);}catch(Exception e)when(e is IOException or UnauthorizedAccessException or DbException or DbUpdateException){return Fail(503,"MEDIA_UNAVAILABLE","Private storage is unavailable or persistence is unconfirmed. No successful upload is implied; retry with the original upload key.");}}
 IActionResult Fail(int status,string code,string detail){var p=new ProblemDetails{Status=status,Title="Attachment operation failed.",Detail=detail};p.Extensions["code"]=code;return StatusCode(status,p);}
 [HttpPost("/api/users/me/media"),HttpPost("/user/actions/media"),RequestSizeLimit(9*1024*1024)]
 public Task<IActionResult> Upload(CancellationToken ct)=>Run(async()=>{
  if(Request.Query.Count!=0||!Request.HasFormContentType||!Guid.TryParseExact(Request.Headers["Idempotency-Key"].ToString(),"D",out var command))throw new ResourceFailure(400,"VALIDATION_ERROR","Multipart upload and unique upload key required.");
  var form=await Request.ReadFormAsync(ct);if(form.Files.Count!=1||form.Files[0].Name!="file"||form.Keys.Any(k=>k!="purpose")||form["purpose"].Count!=1)throw new ResourceFailure(400,"VALIDATION_ERROR","Only file and purpose are accepted.");
  var file=form.Files[0];if(file.Length is <1 or >8*1024*1024)throw new ResourceFailure(413,"FILE_TOO_LARGE","Maximum image size is 8 MiB.");using var bytes=new MemoryStream();await file.CopyToAsync(bytes,ct);return Ok(await media.UploadAsync(Owner,command,form["purpose"].ToString(),file.FileName,file.ContentType,bytes.ToArray(),ct));
 });
 [HttpGet("/api/users/me/media/{id:guid}/download"),HttpGet("/user/actions/media/{id:guid}/download")]
 public Task<IActionResult> Download(Guid id,CancellationToken ct)=>Run(async()=>{if(Request.Query.Count!=0)throw new ResourceFailure(400,"VALIDATION_ERROR","No owner or file selectors are accepted.");var file=await media.DownloadAsync(Owner,id,ct);return File(file.Bytes,file.Type,file.Name);});
}
