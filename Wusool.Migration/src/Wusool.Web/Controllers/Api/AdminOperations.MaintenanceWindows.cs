using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Administration;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 private sealed record MaintenanceWindowInput(string Scope,DateTimeOffset StartsAt,DateTimeOffset EndsAt,bool Enabled,string Message,string Reason);
 [HttpPost("/api/admin/maintenance/windows"),RequestSizeLimit(8192)]
 public Task<IActionResult> CreateMaintenanceWindow(JsonElement body,CancellationToken ct)=>Run(async()=>{
  var input=ManagementController.Input<MaintenanceWindowInput>(body);ValidateWindow(input);var id=Command();
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var old=await db.Set<MaintenanceWindow>().SingleOrDefaultAsync(w=>w.Id==id,ct);
  if(old!=null){if(old.Scope!=input.Scope||old.StartsAt!=input.StartsAt||old.EndsAt!=input.EndsAt||old.Enabled!=input.Enabled||old.Message!=input.Message.Trim())throw new ResourceFailure(409,"IDEMPOTENCY_CONFLICT","Window retry differs.");return WindowResult(old);}
  await WindowOverlap(id,input,ct);var row=new MaintenanceWindow{Id=id,Scope=input.Scope,StartsAt=input.StartsAt.ToUniversalTime(),EndsAt=input.EndsAt.ToUniversalTime(),Enabled=input.Enabled,Message=input.Message.Trim()};db.Add(row);Audit("create-maintenance-window","maintenance-window",id.ToString(),input.Reason.Trim());await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return WindowResult(row);
 });
 [HttpPut("/api/admin/maintenance/windows/{id:guid}"),RequestSizeLimit(8192)]
 public Task<IActionResult> UpdateMaintenanceWindow(Guid id,JsonElement body,CancellationToken ct)=>Run(async()=>{
  var input=ManagementController.Input<MaintenanceWindowInput>(body);ValidateWindow(input);var expected=Expected();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var row=await db.Set<MaintenanceWindow>().SingleOrDefaultAsync(w=>w.Id==id,ct)??throw Missing();
  if(row.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Window changed; reload.");if(row.Scope!=input.Scope)throw Invalid("Window portal is immutable.");if(row.StartsAt<=DateTimeOffset.UtcNow&&row.StartsAt!=input.StartsAt)throw Invalid("The original start of an elapsed/active window must be retained.");
  await WindowOverlap(id,input,ct);row.StartsAt=input.StartsAt.ToUniversalTime();row.EndsAt=input.EndsAt.ToUniversalTime();row.Message=input.Message.Trim();row.Enabled=input.Enabled;Audit("update-maintenance-window","maintenance-window",id.ToString(),input.Reason.Trim());await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return WindowResult(row);
 });
 static void ValidateWindow(MaintenanceWindowInput input){if(input.Scope is not("user" or "organization" or "visitor")||input.StartsAt==default||input.EndsAt<=input.StartsAt||input.Enabled&&input.EndsAt<=DateTimeOffset.UtcNow||string.IsNullOrWhiteSpace(input.Message)||input.Message.Length>2000||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)throw Invalid("A non-Admin portal, ordered finite dates, message and reason are required. Enabled windows must not be expired.");}
 async Task WindowOverlap(Guid id,MaintenanceWindowInput input,CancellationToken ct){if(input.Enabled&&await db.Set<MaintenanceWindow>().AnyAsync(w=>w.Id!=id&&w.Scope==input.Scope&&w.Enabled&&w.StartsAt<input.EndsAt&&(w.EndsAt==null||w.EndsAt>input.StartsAt),ct))throw new ResourceFailure(409,"MAINTENANCE_OVERLAP","An enabled window overlaps. Review and explicitly disable or end it first.");}
 static object WindowResult(MaintenanceWindow row)=>new{row.Id,row.Scope,row.StartsAt,row.EndsAt,row.Message,row.Enabled,row.Version};
}
