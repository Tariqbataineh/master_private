using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Security;
using Wusool.Application.Catalog;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 private sealed record BulkDeviceInput(IReadOnlyList<ReadItem> Items,string Reason);
 [HttpPost("/api/admin/security/session-records/revoke-selected"),RequestSizeLimit(65536)]
 public Task<IActionResult> RevokeSelectedDevices(JsonElement body,CancellationToken ct)=>Run(async()=>{
  var input=ManagementController.Input<BulkDeviceInput>(body);if(input.Items.Count is <1 or >100||input.Items.Any(i=>i==null)||input.Items.Select(i=>i.Id).Distinct().Count()!=input.Items.Count||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)throw Invalid("Select 1–100 exact session versions and a reason.");
  var ids=input.Items.Select(i=>i.Id).ToArray();var expected=input.Items.ToDictionary(i=>i.Id,i=>i.Version);
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var rows=await db.Set<AccountSession>().Where(s=>ids.Contains(s.Id)).ToListAsync(ct);if(rows.Count!=ids.Length)throw Missing();if(rows.Any(s=>s.Version!=expected[s.Id]))throw new ResourceFailure(412,"CONFLICT","A selected device changed; reload all selections.");
  var now=DateTimeOffset.UtcNow;foreach(var row in rows){row.RevokedAt??=now;Audit("revoke-selected-device","account-session",row.Id.ToString(),input.Reason.Trim());}await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{revoked=rows.Count};
 });
 [HttpGet("/api/admin/security/events")]
 public Task<IActionResult> SecurityEvents([FromQuery]int page=1,CancellationToken ct=default)=>Run(async()=>{Page(page);var q=db.Set<SecurityEvent>().AsNoTracking();return new{page,total=await q.CountAsync(ct),items=await q.OrderByDescending(e=>e.OccurredAt).ThenBy(e=>e.Id).Skip((page-1)*100).Take(100).Select(e=>new{e.Id,e.UserId,e.Event,e.OccurredAt,e.CorrelationId}).ToListAsync(ct)};},"page");
}
