using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Web.Controllers.Api;
using Wusool.Web.Controllers.User;

namespace Wusool.Web.Controllers.OrganizationPortal;

[UserMvcValidation]
public abstract class OrganizationMvcController : Controller
{
 protected string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity required.");
 protected ManagementActor Actor => new(Owner,false);
 protected T Service<T>() where T:notnull => HttpContext.RequestServices.GetRequiredService<T>();
 protected T Input<T>(JsonElement value) => ManagementController.Input<T>(value);
 protected Guid Expected()
 {
  var tag=Request.Headers.IfMatch.ToString();
  if(tag.Length==0)throw new ResourceFailure(428,"PRECONDITION_REQUIRED","Load the current version first.");
  if(tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var id))throw new ResourceFailure(400,"VALIDATION_ERROR","One strong ETag required.");return id;
 }
 protected async Task<MembershipContext> Context(CancellationToken ct)
 {
  var context=await Service<IOrganizationAccess>().ContextAsync(Owner,ct);
  if(context is null||context.OrganizationStatus!="active"||context.ApprovalStatus!="approved")throw new ResourceFailure(403,"MEMBERSHIP_REQUIRED","Approved active organization membership required.");return context;
 }
 protected IActionResult Versioned(object value,Guid version,int status=200){Response.Headers.ETag='"'+version.ToString("N")+'"';return StatusCode(status,value);}
 protected async Task<IActionResult> Execute(Func<Task<IActionResult>> action,CancellationToken ct,params string[] query)
 {
  try{
   if(!User.IsInRole("Organization"))return Forbid();
   if(Request.Query.Any(q=>!query.Contains(q.Key,StringComparer.Ordinal)||q.Value.Count!=1))throw new ResourceFailure(400,"VALIDATION_ERROR","Unsupported or duplicate selectors.");
   await Context(ct);return await action();
  }catch(ResourceFailure e){var p=new ProblemDetails{Status=e.Status,Title="Organization operation failed.",Detail=e.Message};p.Extensions["code"]=e.Code;return StatusCode(e.Status,p);}
  catch(DbUpdateConcurrencyException){return Problem(statusCode:412,title:"Resource changed; reload.");}
  catch(Exception e)when(e is DbException or DbUpdateException or IOException or UnauthorizedAccessException){return Problem(statusCode:503,title:"Storage unavailable; persistence is not confirmed.");}
 }
}
