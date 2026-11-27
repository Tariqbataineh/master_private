using System.Data.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Application.Communication;

namespace Wusool.Web.Controllers.Api;

[Authorize(Roles="Admin")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AuditController(IConfiguration configuration):ApiControllerBase
{
    [HttpGet("/api/audit")]
    public async Task<IActionResult> List([FromQuery]string? entityType=null,[FromQuery]string? entityId=null,[FromQuery]int page=1,[FromQuery]int pageSize=50,CancellationToken ct=default)
    {
        if(Request.Query.Any(q=>q.Key is not("entityType" or "entityId" or "page" or "pageSize")||q.Value.Count!=1)||page<1||page>100000||pageSize<1||pageSize>100||entityType?.Length>100||entityId?.Length>450)return Problem(statusCode:400,title:"Invalid audit query.");
        if(string.IsNullOrWhiteSpace(configuration.GetConnectionString("Wusool")))return Problem(statusCode:503,title:"Audit storage is not configured.");
        try{return Ok(await HttpContext.RequestServices.GetRequiredService<IAuditReader>().ListAsync(entityType,entityId,page,pageSize,ct));}
        catch(DbException){return Problem(statusCode:503,title:"Audit storage is unavailable.");}
    }
}
