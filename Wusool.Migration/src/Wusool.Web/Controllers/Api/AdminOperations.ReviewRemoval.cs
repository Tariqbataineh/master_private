using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Reviews;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 private sealed record ReviewDeletion(string Reason);
 [HttpDelete("/api/admin/reviews/{id:guid}"),RequestSizeLimit(4096)]
 public Task<IActionResult> RetainDeletedReview(Guid id,JsonElement body,CancellationToken ct)=>Run(async()=>{var input=ManagementController.Input<ReviewDeletion>(body);var expected=Expected();if(string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)throw Invalid("Moderated removal reason required.");await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var row=await db.VisitReviews.SingleOrDefaultAsync(r=>r.Id==id&&!r.IsDeleted,ct)??throw Missing();if(row.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Review changed.");row.IsDeleted=true;row.ModerationLocked=true;row.ReviewedById=Actor;row.ReviewedAt=DateTimeOffset.UtcNow;db.Add(new ReviewModerationEvent{ReviewId=id,ActorId=Actor,Action="admin-soft-delete",Reason=input.Reason.Trim()});Audit("soft-delete-review","visit-review",id.ToString(),input.Reason.Trim());await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{row.Id,row.Version,deleted=true,historyRetained=true};});
}
