using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wusool.Domain.Schema.Administration;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Configuration;
namespace Wusool.Web.Controllers.Api;
[Authorize,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class ClientIncidentController(WusoolDbContext db,IWebHostEnvironment environment):ApiControllerBase
{
 [System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
 public sealed record IncidentInput(string Code,string Page);
 [HttpPost("/api/client/incidents"),EnableRateLimiting("client-incidents"),RequestSizeLimit(2048)]
 public async Task<IActionResult> Report(IncidentInput input,CancellationToken ct){if(Request.Query.Count!=0||input.Code is not("JS_UNCAUGHT" or "LOCAL_RESOURCE_FAILED")||input.Page.Length>500)return BadRequest();var page=CompleteFrontendHosting.Inventory(environment).Pages.SingleOrDefault(p=>p.Route==input.Page);if(page?.Role==null||!User.IsInRole(page.Role))return Forbid();db.Add(new RuntimeIncident{Code=input.Code,Route=page.Route,CorrelationId=HttpContext.TraceIdentifier,SanitizedDetail=System.Text.Json.JsonSerializer.Serialize(new{actorId=User.FindFirstValue(ClaimTypes.NameIdentifier),source="authenticated-client-signal-unverified"}),OccurredAt=DateTimeOffset.UtcNow});try{await db.SaveChangesAsync(ct);return Accepted(new{recorded=true,verifiedRootCause=false});}catch(Exception e)when(e is System.Data.Common.DbException or Microsoft.EntityFrameworkCore.DbUpdateException){return StatusCode(503);}}
}
