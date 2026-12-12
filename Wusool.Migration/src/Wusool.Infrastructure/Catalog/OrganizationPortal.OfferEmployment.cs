using System.Data;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
namespace Wusool.Infrastructure.Catalog;
public sealed partial class OrganizationPortal
{
 public async Task<object> ConfirmOfferEmploymentAsync(string owner,Guid offer,Guid expected,Guid applicationExpected,CancellationToken ct){var c=await RecruitContext(owner,ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var row=await db.JobOffers.SingleOrDefaultAsync(o=>o.Id==offer&&ScopedApplications(c).Any(a=>a.Id==o.ApplicationId),ct)??throw Missing();if(row.Version!=expected)throw new ResourceFailure(412,"STALE_VERSION","Offer changed.");if(row.State!="accepted")throw new ResourceFailure(409,"OFFER_NOT_ACCEPTED","Candidate acceptance is required; no employment start is implied.");await ConfirmEmploymentAsync(owner,row.ApplicationId,applicationExpected,ct);await tx.CommitAsync(ct);return new{row.Id,revision=row.Version,row.EmploymentStatus,row.StartedAt};}
}
