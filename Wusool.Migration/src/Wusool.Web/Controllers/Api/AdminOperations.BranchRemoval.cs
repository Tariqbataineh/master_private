using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Bookings;

namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 private sealed record BranchArchiveReason(string Reason);
 [HttpPost("/api/admin/branches/{id:guid}/archive"),RequestSizeLimit(8192)]
 public Task<IActionResult> ArchiveBranch(Guid id,JsonElement body,CancellationToken ct)=>Run(async()=>{
  var input=ManagementController.Input<BranchArchiveReason>(body);var version=Expected();
  if(string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)throw Invalid("A branch archive reason is required (maximum 2000 characters).");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var branch=await db.Set<Branch>().AsTracking().SingleOrDefaultAsync(b=>b.Id==id&&!b.IsDeleted,ct)??throw Missing();
  if(branch.Version!=version)throw new ResourceFailure(412,"CONFLICT","Branch changed; reload before archiving.");
  if(await db.Set<Booking>().AnyAsync(b=>b.BranchId==id&&!b.IsDeleted&&(b.Status=="pending"||b.Status=="confirmed"||b.Status=="in-progress"||b.Status=="waitlisted"),ct))throw new ResourceFailure(409,"ACTIVE_BOOKINGS","Resolve active bookings before archiving this branch. No data changed.");
  var previous=JsonSerializer.Serialize(new{branch.Status,branch.IsPublished,branch.BookingEnabled,branch.Active});
  branch.IsDeleted=true;branch.IsPublished=false;branch.BookingEnabled=false;branch.Active=false;branch.Version=Guid.NewGuid();branch.UpdatedAt=DateTimeOffset.UtcNow;
  Audit("archive-branch","branch",id.ToString(),previous+"; "+input.Reason.Trim());
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{branch.Id,branch.Version,archived=true,historyRetained=true};
 });
}
