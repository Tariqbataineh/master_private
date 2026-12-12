using System.Data;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Communication;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed class OrganizationNotifications(WusoolDbContext db,IOrganizationAccess access):IOrganizationNotifications
{
    private async Task<IQueryable<OrganizationNotification>> Scope(string owner,CancellationToken ct)
    {
        var context=await access.ContextAsync(owner,ct)??throw new ResourceFailure(403,"REPRESENTATIVE_REQUIRED","A single active organization assignment is required.");
        if(context.OrganizationStatus is not("active" or "pending" or "rejected"))throw new ResourceFailure(403,"FORBIDDEN","Organization access is unavailable.");
        var q=db.Set<OrganizationNotification>().Where(n=>n.OrganizationId==context.OrganizationId&&!n.IsDeleted);
        if(!context.AllBranches)q=q.Where(n=>n.BranchId==null||context.BranchIds.Contains(n.BranchId.Value));return q;
    }
    public async Task<CatalogPage<OrganizationNotice>> ListAsync(string owner,int page,int pageSize,CancellationToken ct)
    {
        var q=(await Scope(owner,ct)).AsNoTracking();
        var choices=await db.Set<Wusool.Domain.Catalog.OrganizationMembership>().AsNoTracking().Where(m=>m.UserId==owner&&m.Active).Select(m=>new{m.NotifyBranchReviews,m.NotifyBookings,m.NotifyReports,m.NotifyPayments}).SingleAsync(ct);
        if(choices.NotifyBranchReviews==false)q=q.Where(n=>n.Type!="branch"&&n.Type!="branch-review"&&n.Type!="review");
        if(choices.NotifyBookings==false)q=q.Where(n=>n.Type!="visit"&&n.Type!="booking"&&n.Type!="ticket");
        if(choices.NotifyReports==false)q=q.Where(n=>n.Type!="report"&&n.Type!="ai-report"&&n.Type!="accessibility");
        if(choices.NotifyPayments==false)q=q.Where(n=>n.Type!="payment"&&n.Type!="subscription");
        var count=await q.CountAsync(ct);var rows=await q.OrderByDescending(n=>n.CreatedAt).ThenBy(n=>n.Id).Skip((page-1)*pageSize).Take(pageSize).Select(n=>new OrganizationNotice(n.Id,n.Type,n.Title,n.Message,n.CreatedAt,n.ReadAt!=null,n.Version)).ToListAsync(ct);return new(rows,count,page,pageSize);
    }
    public async Task<IReadOnlyList<OrganizationNoticeState>> ChangeAsync(string owner,IReadOnlyList<OrganizationNoticeChange> changes,CancellationToken ct)
    {
        if(changes.Count>500||changes.Select(c=>c.Id).Distinct().Count()!=changes.Count||changes.Any(c=>c.Action is not("read" or "unread" or "archive")))throw new ResourceFailure(400,"VALIDATION_ERROR","Supply distinct notification identifiers, expected versions and named actions.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var q=await Scope(owner,ct);var ids=changes.Select(c=>c.Id).ToArray();var rows=await q.Where(n=>ids.Contains(n.Id)).ToListAsync(ct);
        if(rows.Count!=changes.Count)throw new ResourceFailure(404,"NOT_FOUND","A notification is unavailable or outside your scope.");
        var byId=rows.ToDictionary(n=>n.Id);foreach(var change in changes)if(byId[change.Id].Version!=change.Version)throw new ResourceFailure(412,"CONFLICT","A notification changed. Reload before retrying.");
        var now=DateTimeOffset.UtcNow;
        foreach(var change in changes){var row=byId[change.Id];if(change.Action=="read")row.ReadAt??=now;else if(change.Action=="unread")row.ReadAt=null;else row.IsDeleted=true;row.Version=Guid.NewGuid();db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=owner,Action="organization-notice-"+change.Action,ResourceType="organization-notification",ResourceId=row.Id.ToString(),OccurredAt=now});}
        await db.SaveChangesAsync(ct);var result=rows.Select(n=>new OrganizationNoticeState(n.Id,n.Version,n.ReadAt!=null,n.IsDeleted)).ToArray();await tx.CommitAsync(ct);return result;
    }
}
