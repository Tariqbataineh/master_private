using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed class OrganizationAccess(WusoolDbContext db):IOrganizationAccess
{
    public async Task<MembershipContext?> ContextAsync(string owner,CancellationToken ct)
    {
        // Reject ambiguous contexts rather than choosing the first organization or browser selector.
        var rows=await db.Set<OrganizationMembership>().AsNoTracking().Where(m=>m.UserId==owner&&m.Active&&!m.Organization.IsDeleted)
            .OrderBy(m=>m.Id).Take(2).Select(m=>new MembershipContext(m.Id,m.OrganizationId,m.Organization.Status,m.Organization.ApprovalStatus,m.MembershipRole,m.AllBranches,
                m.Branches.Select(b=>b.BranchId).ToList(),new(m.ServiceManagement,m.BookingManagement,m.QueueManagement,m.AccessibilityEvidence,m.Reporting,m.AuditHistory))).ToListAsync(ct);
        return rows.Count==1?rows[0]:null;
    }
    public Task<bool> AllowsAsync(string owner,Guid organization,Guid branch,string permission,CancellationToken ct)
    {
        var q=db.Set<OrganizationMembership>().AsNoTracking().Where(m=>m.UserId==owner&&m.OrganizationId==organization&&m.Active&&!m.Organization.IsDeleted&&
            m.Organization.Status=="active"&&m.Organization.ApprovalStatus=="approved"&&
            db.Set<Branch>().Any(b=>b.Id==branch&&b.OrganizationId==organization&&!b.IsDeleted)&&
            (m.AllBranches||m.Branches.Any(b=>b.BranchId==branch)));
        q=permission switch{
            "serviceManagement"=>q.Where(m=>m.ServiceManagement),"bookingManagement"=>q.Where(m=>m.BookingManagement),
            "queueManagement"=>q.Where(m=>m.QueueManagement),"accessibilityEvidence"=>q.Where(m=>m.AccessibilityEvidence),
            "reporting"=>q.Where(m=>m.Reporting),"auditHistory"=>q.Where(m=>m.AuditHistory),_=>q.Where(_=>false)};
        return q.AnyAsync(ct);
    }
}
