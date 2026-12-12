using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Catalog;
namespace Wusool.Infrastructure.Catalog;
public sealed partial class OrganizationPortal
{
 public async Task<object> BranchReviewHistoryAsync(string owner,CancellationToken ct){var c=await Context(owner,ct);var branches=Branches(c);return new{items=await(from r in db.Set<BranchReviewDecision>().AsNoTracking() join b in branches on r.BranchId equals b.Id orderby r.CreatedAt descending,r.Id select new{r.Id,branchId=b.Id,entityId=b.Id,branchName=b.Name,b.City,reference=r.Id.ToString(),status=r.State=="pending-review"?"pending":r.State,nativeState=r.State,reason=r.Reason,submittedAt=r.SubmittedAt,reviewedAt=r.DecidedAt,createdAt=r.CreatedAt,score=(decimal?)null}).Take(500).ToListAsync(ct),limit=500};}
}
