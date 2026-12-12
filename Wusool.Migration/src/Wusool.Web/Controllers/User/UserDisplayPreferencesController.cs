using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Profiles;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Web.Controllers.User;

[Authorize(Roles="User")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserDisplayPreferencesController(WusoolDbContext db):UserMvcController
{
 private string Owner=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new InvalidOperationException("Identity missing");
 private ObjectResult Failure(int status,string code,string detail)
 {
  var p=new ProblemDetails{Status=status,Title="Display preferences could not be saved.",Detail=detail};p.Extensions["code"]=code;return new ObjectResult(p){StatusCode=status};
 }
 // Display section of the shared UserPreferences row; DisplayVersion null = never saved.
 private IActionResult Data(UserPreferences? row)
 {
  var saved=row?.DisplayVersion is Guid version?version:(Guid?)null;
  if(saved is Guid tag)Response.Headers.ETag='"'+tag.ToString("N")+'"';
  return Ok(new{exists=saved is not null,language=saved is null?"en":row!.Language??"en",theme=saved is null?"system":row!.Theme??"system",version=saved?.ToString("N")});
 }
 [HttpGet("/api/users/me/display-preferences"),HttpGet("/user/actions/display-preferences")]
 public async Task<IActionResult> Get(CancellationToken ct)
 {
  if(Request.Query.Count!=0)return Failure(400,"VALIDATION_ERROR","Self preferences accept no selectors.");
  try{return Data(await db.UserPreferences.AsNoTracking().SingleOrDefaultAsync(x=>x.UserId==Owner,ct));}
  catch(DbException){return Failure(503,"STORAGE_UNAVAILABLE","SQL storage is unavailable.");}
 }
 [HttpPut("/api/users/me/display-preferences"),HttpPost("/user/actions/display-preferences/save")]
 [RequestSizeLimit(2048)]
 public async Task<IActionResult> Save([FromBody]JsonElement body,CancellationToken ct)
 {
  if(Request.Query.Count!=0||body.ValueKind!=JsonValueKind.Object)return Failure(400,"VALIDATION_ERROR","Provide language and theme only.");
  var fields=body.EnumerateObject().ToArray();
  if(fields.Length!=2||fields.Select(x=>x.Name).Distinct().Count()!=2||fields.Any(x=>x.Name is not("language" or "theme")||x.Value.ValueKind!=JsonValueKind.String))return Failure(400,"VALIDATION_ERROR","Provide explicit language and theme.");
  var language=body.GetProperty("language").GetString();var theme=body.GetProperty("theme").GetString();
  if(language is not("en" or "ar")||theme is not("light" or "dark" or "system"))return Failure(400,"VALIDATION_ERROR","Unsupported language or theme.");
  var create=Request.Headers.IfNoneMatch.ToString()=="*"&&Request.Headers.IfMatch.Count==0;
  Guid expected=default;
  if(!create){var tag=Request.Headers.IfMatch.ToString();if(tag.Length==0)return Failure(428,"PRECONDITION_REQUIRED","Load preferences before saving.");if(Request.Headers.IfNoneMatch.Count!=0||tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out expected))return Failure(400,"VALIDATION_ERROR","A single strong ETag is required.");}
  try
  {
   await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
   var row=await db.UserPreferences.SingleOrDefaultAsync(x=>x.UserId==Owner,ct);
   if(create&&row?.DisplayVersion is not null)return Failure(409,"CONFLICT","Preferences exist; reload before saving.");
   if(!create&&(row?.DisplayVersion is null||row.DisplayVersion!=expected))return Failure(412,"CONFLICT","Preferences changed; reload before saving.");
   var now=DateTimeOffset.UtcNow;
   if(row is null){row=new(){UserId=Owner,CreatedAt=now};db.UserPreferences.Add(row);}
   row.Language=language;row.Theme=theme;row.DisplayVersion=Guid.NewGuid();row.UpdatedAt=now;
   db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=Owner,Action="save-display-preferences",ResourceType="user-preferences",ResourceId=Owner,OccurredAt=now});
   await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Data(row);
  }
  catch(DbUpdateConcurrencyException){return Failure(412,"CONFLICT","Preferences changed; reload before saving.");}
  catch(Exception e)when(e is DbException or DbUpdateException){return Failure(503,"STORAGE_UNAVAILABLE","Save was not confirmed. Reload to check SQL persistence.");}
 }
}
