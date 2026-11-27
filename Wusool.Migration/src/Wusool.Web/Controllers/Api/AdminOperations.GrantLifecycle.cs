using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Billing;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 private sealed record GrantLifecycleInput(string Status,string Reason);
 [HttpPost("/api/admin/subscriptions/{id:guid}/lifecycle"),RequestSizeLimit(4096)]
 public Task<IActionResult> GrantLifecycle(Guid id,JsonElement body,CancellationToken ct)=>Run(async()=>{var input=ManagementController.Input<GrantLifecycleInput>(body);var expected=Expected();if(input.Status is not("active" or "paused" or "cancelled")||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)throw Invalid("Explicit grant status and reason required.");await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var row=await db.Set<Subscription>().SingleOrDefaultAsync(s=>s.Id==id,ct)??throw Missing();if(row.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Subscription changed.");if(row.Origin!="admin-grant")throw new ResourceFailure(409,"PROVIDER_REQUIRED","Paid/external subscriptions require authoritative provider lifecycle confirmation.");if(row.Status=="cancelled"&&input.Status!="cancelled")throw new ResourceFailure(409,"GRANT_CANCELLED","Cancelled grant requires a separately explicit reviewed grant command.");if(input.Status=="active"&&!row.NonExpiring&&row.EndDate<=DateTimeOffset.UtcNow)throw new ResourceFailure(409,"GRANT_EXPIRED","Cannot resume an expired grant.");var before=row.Status;if(before!=input.Status){row.Status=input.Status;row.Version=Guid.NewGuid();row.UpdatedAt=DateTimeOffset.UtcNow;Audit("admin-grant-lifecycle","subscription",id.ToString(),before+" -> "+row.Status+"; "+input.Reason.Trim());await db.SaveChangesAsync(ct);}await tx.CommitAsync(ct);return new{row.Id,row.Status,row.Version};});
}
