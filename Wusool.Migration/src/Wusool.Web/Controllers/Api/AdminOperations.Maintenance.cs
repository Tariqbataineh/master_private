using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Administration;
using Wusool.Application.Catalog;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 [HttpGet("/api/admin/maintenance")]
 public Task<IActionResult> Maintenance(CancellationToken ct)=>Run(async()=>new{items=await db.Set<MaintenanceWindow>().AsNoTracking().Where(w=>w.Scope=="user"||w.Scope=="organization"||w.Scope=="visitor").OrderBy(w=>w.Scope).ThenByDescending(w=>w.StartsAt).Select(w=>new{w.Id,w.Scope,w.StartsAt,w.EndsAt,w.Message,w.Enabled,w.Version}).ToListAsync(ct)});
 private sealed record MaintenanceInput(bool Enabled,string Message,string Reason);
 [HttpPut("/api/admin/maintenance/{scope}"),RequestSizeLimit(8192)]
 public Task<IActionResult> SetMaintenance(string scope,JsonElement body,CancellationToken ct)=>Run(async()=>{if(scope is not("user" or "organization" or "visitor"))throw Invalid("Explicit non-Admin portal required.");var input=ManagementController.Input<MaintenanceInput>(body);if(string.IsNullOrWhiteSpace(input.Message)||input.Message.Length>2000||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)throw Invalid("Message and change reason required.");var create=Request.Headers.IfNoneMatch=="*"&&Request.Headers.IfMatch.Count==0;Guid? expected=create?null:Expected();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var rows=await db.Set<MaintenanceWindow>().Where(w=>w.Scope==scope).ToListAsync(ct);if(rows.Count>1)throw new ResourceFailure(409,"LEGACY_MAINTENANCE_REVIEW","Multiple historical windows require explicit review; no implicit merge.");var row=rows.SingleOrDefault();if(create&&row!=null||!create&&(row==null||row.Version!=expected))throw new ResourceFailure(412,"CONFLICT","Maintenance settings changed.");if(row!=null&&row.EndsAt!=null)throw new ResourceFailure(409,"SCHEDULED_WINDOW_REVIEW","Historical scheduled window must not be silently repurposed.");if(row==null){row=new(){Scope=scope,StartsAt=DateTimeOffset.UtcNow};db.Add(row);}row.Enabled=input.Enabled;row.Message=input.Message.Trim();Audit("maintenance-"+(input.Enabled?"enable":"disable"),"portal",scope,input.Reason.Trim());await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{row.Id,row.Scope,row.StartsAt,row.EndsAt,row.Message,row.Enabled,row.Version};});
}
