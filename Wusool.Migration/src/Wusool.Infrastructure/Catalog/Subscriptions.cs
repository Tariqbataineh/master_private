using System.Data;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Billing;
using Wusool.Application.Catalog;
using Wusool.Domain.Billing;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed class Subscriptions(WusoolDbContext db):ISubscriptions
{
    public async Task<CatalogPage<SubscriptionData>> ListAsync(ManagementActor actor,int page,int pageSize,CancellationToken ct)
    {
        if(!actor.IsAdmin)throw new ResourceFailure(403,"FORBIDDEN","Administrator authorization is required.");
        var q=db.Set<Subscription>().AsNoTracking();var count=await q.CountAsync(ct);
        var rows=await q.OrderBy(s=>s.Id).Skip((page-1)*pageSize).Take(pageSize).Select(s=>new SubscriptionData(s.Id,s.OrganizationId,s.Origin,s.Status,s.StartDate,s.EndDate,s.NonExpiring,s.Version,new(s.Entitlements.Branches,s.Entitlements.OrganizationUsers,s.Entitlements.AiAnalysesPerMonth,s.Entitlements.ServiceManagement,s.Entitlements.BookingManagement,s.Entitlements.QueueManagement,s.Entitlements.AccessibilityEvidence,s.Entitlements.Reporting,s.Entitlements.AuditHistory))).ToListAsync(ct);
        return new(rows,count,page,pageSize);
    }
    private static SubscriptionData Dto(Subscription s)=>new(s.Id,s.OrganizationId,s.Origin,s.Status,s.StartDate,s.EndDate,s.NonExpiring,s.Version,
        new(s.Entitlements.Branches,s.Entitlements.OrganizationUsers,s.Entitlements.AiAnalysesPerMonth,s.Entitlements.ServiceManagement,s.Entitlements.BookingManagement,s.Entitlements.QueueManagement,s.Entitlements.AccessibilityEvidence,s.Entitlements.Reporting,s.Entitlements.AuditHistory));
    public async Task<SubscriptionData?> CurrentAsync(Guid organization,CancellationToken ct)
    {
        var now=DateTimeOffset.UtcNow;
        var row=await db.Set<Subscription>().AsNoTracking().Include(s=>s.Entitlements).Where(s=>s.OrganizationId==organization&&s.Status=="active"&&s.StartDate<=now&&(s.NonExpiring||s.EndDate>now))
            .OrderByDescending(s=>s.Origin=="admin-grant").ThenByDescending(s=>s.UpdatedAt).ThenBy(s=>s.Id).FirstOrDefaultAsync(ct);
        if (row is null) return null;
        var subscription = Dto(row);
        var branchLimit = await CatalogLimits.ActiveBranchAllowance(db, organization, now, ct);
        return branchLimit is int limit
            ? subscription with { Entitlements = subscription.Entitlements with { Branches = limit } }
            : subscription;
    }
    public async Task<SubscriptionData?> GrantAsync(Guid organization,CancellationToken ct)
    {
        var row=await db.Set<Subscription>().AsNoTracking().Include(s=>s.Entitlements).SingleOrDefaultAsync(s=>s.OrganizationId==organization&&s.Origin=="admin-grant",ct);
        return row is null?null:Dto(row);
    }
    public async Task<bool> AllowsAsync(Guid organization,string feature,CancellationToken ct)
    {
        var s=await CurrentAsync(organization,ct);if(s is null)return false;
        return feature switch{"serviceManagement"=>s.Entitlements.ServiceManagement,"bookingManagement"=>s.Entitlements.BookingManagement,"queueManagement"=>s.Entitlements.QueueManagement,"accessibilityEvidence"=>s.Entitlements.AccessibilityEvidence,"reporting"=>s.Entitlements.Reporting,"auditHistory"=>s.Entitlements.AuditHistory,_=>false};
    }
    public async Task<SubscriptionData> GrantAsync(string actor,EnterpriseGrant input,bool create,Guid? expected,CancellationToken ct)
    {
        var e=input.Entitlements;
        if(string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Trim().Length>4000||e.Branches<1||e.OrganizationUsers<1||e.AiAnalysesPerMonth<0||
            (input.NonExpiring?input.EndDate is not null:input.EndDate is null||input.EndDate<=input.StartDate))throw new ResourceFailure(400,"VALIDATION_ERROR","Provide a reason, explicit entitlement limits and a valid expiry choice.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(!await db.Set<Organization>().AnyAsync(o=>o.Id==input.OrganizationId&&!o.IsDeleted,ct))throw new ResourceFailure(404,"NOT_FOUND","Organization not found.");
        if(await db.Set<Branch>().CountAsync(b=>b.OrganizationId==input.OrganizationId&&!b.IsDeleted,ct)>e.Branches||
            await db.Set<OrganizationMembership>().CountAsync(m=>m.OrganizationId==input.OrganizationId&&m.Active,ct)>e.OrganizationUsers)throw new ResourceFailure(409,"ENTITLEMENT_IN_USE","Limits cannot be lower than current branch or membership usage.");
        var s=await db.Set<Subscription>().Include(x=>x.Entitlements).SingleOrDefaultAsync(s=>s.OrganizationId==input.OrganizationId&&s.Origin=="admin-grant",ct);
        if(create&&s is not null)throw new ResourceFailure(409,"CONFLICT","A grant already exists. Reload before changing it.");
        if(!create&&s is null)throw new ResourceFailure(404,"NOT_FOUND","Grant not found.");
        if(!create&&s!.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Grant changed; reload before retrying.");
        if(s is null){s=new(){Id=Guid.NewGuid(),OrganizationId=input.OrganizationId,Origin="admin-grant",Entitlements=new()};s.Entitlements.SubscriptionId=s.Id;db.Add(s);}
        s.StartDate=input.StartDate;s.EndDate=input.EndDate;s.NonExpiring=input.NonExpiring;s.Status="active";s.UpdatedAt=DateTimeOffset.UtcNow;s.Version=Guid.NewGuid();
        s.Entitlements.Branches=e.Branches;s.Entitlements.OrganizationUsers=e.OrganizationUsers;s.Entitlements.AiAnalysesPerMonth=e.AiAnalysesPerMonth;
        s.Entitlements.ServiceManagement=e.ServiceManagement;s.Entitlements.BookingManagement=e.BookingManagement;s.Entitlements.QueueManagement=e.QueueManagement;s.Entitlements.AccessibilityEvidence=e.AccessibilityEvidence;s.Entitlements.Reporting=e.Reporting;s.Entitlements.AuditHistory=e.AuditHistory;
        db.Add(new SubscriptionGrantHistory{Id=Guid.NewGuid(),SubscriptionId=s.Id,ActorId=actor,Reason=input.Reason.Trim(),At=s.UpdatedAt,StartDate=s.StartDate,EndDate=s.EndDate,NonExpiring=s.NonExpiring,
            Branches=e.Branches,OrganizationUsers=e.OrganizationUsers,AiAnalysesPerMonth=e.AiAnalysesPerMonth,ServiceManagement=e.ServiceManagement,BookingManagement=e.BookingManagement,QueueManagement=e.QueueManagement,AccessibilityEvidence=e.AccessibilityEvidence,Reporting=e.Reporting,AuditHistory=e.AuditHistory});
        db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor,Action="grant-enterprise",ResourceType="subscription",ResourceId=s.Id.ToString(),OccurredAt=s.UpdatedAt});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Dto(s);
    }
}
