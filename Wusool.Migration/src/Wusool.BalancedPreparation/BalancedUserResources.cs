using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.BalancedPreparation;

// Inactive source-compatible service; the owner argument is additionally bound to the principal.

public sealed class BalancedUserResources(BalancedPreparationDbContext db,ClaimsPrincipal principal):IUserResources
{
    private void Owner(string owner)
    {if(owner!=BalancedCompatibility.Actor(principal,"User"))throw new ResourceFailure(403,"FORBIDDEN","Account scope mismatch.");}
    public async Task<SavedPlaces> SavedAsync(string owner,CancellationToken ct)
    {
        Owner(owner);var result=new List<Guid>();
        // Preserve the complete legacy list contract, but issue bounded SQL pages.
        for(var page=0;;page++)
        {
            var rows=await db.Set<SavedItem>().AsNoTracking().Where(s=>s.UserId==owner&&s.Kind=="branch").OrderBy(s=>s.BranchId).Skip(checked(page*100)).Take(100).Select(s=>s.BranchId!.Value).ToListAsync(ct);
            result.AddRange(rows);if(rows.Count<100)return new(result);
        }
    }
    public async Task<SavedPlaces> SetSavedAsync(string owner,Guid branch,bool saved,CancellationToken ct)
    {
        Owner(owner);
        // Serialize duplicate insert/delete with publication validation and audit.
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(saved&&!await new BalancedFavoritesStorage(db).Published().AnyAsync(b=>b.Id==branch,ct))throw new ResourceFailure(404,"INVALID_REFERENCE","A published branch is required.");
        var row=await db.Set<SavedItem>().SingleOrDefaultAsync(s=>s.UserId==owner&&s.Kind=="branch"&&s.BranchId==branch,ct);
        if(saved&&row is null)db.Add(BalancedCompatibility.Native(principal,"branch",branch,DateTimeOffset.UtcNow));
        else if(!saved&&row is not null)db.Remove(row);
        if((saved&&row is null)||(!saved&&row is not null))db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=owner,Action=saved?"save-place":"unsave-place",ResourceType="branch",ResourceId=branch.ToString(),OccurredAt=DateTimeOffset.UtcNow});
        await db.SaveChangesAsync(ct);var result=await SavedAsync(owner,ct);await tx.CommitAsync(ct);return result;
    }
    public async Task<CatalogPage<NotificationData>> NotificationsAsync(string owner,int page,int pageSize,CancellationToken ct)
    {
        Owner(owner);BalancedCompatibility.Page(page,pageSize);
        var q=db.Set<PersonalNotification>().AsNoTracking().Where(n=>n.SourceKind=="user"&&n.RecipientUserId==owner);
        var total=await q.CountAsync(ct);
        var rows=await q.OrderByDescending(n=>n.CreatedAt).ThenBy(n=>n.Id).Skip((page-1)*pageSize).Take(pageSize)
            .Select(n=>new NotificationData(n.Id,n.RecipientUserId,n.Title,n.Message,n.BookingReference,n.CreatedAt,n.ReadAt==null?"unread":"read",n.Version)).ToListAsync(ct);
        return new(rows,total,page,pageSize);
    }
    public async Task<NotificationData> ReadNotificationAsync(string owner,Guid id,Guid expected,CancellationToken ct)
    {
        Owner(owner);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var n=await db.Set<PersonalNotification>().SingleOrDefaultAsync(n=>n.SourceKind=="user"&&n.Id==id&&n.RecipientUserId==owner,ct)??throw new ResourceFailure(404,"NOT_FOUND","Notification not found.");
        if(n.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Notification changed; reload before retrying.");
        n.ReadAt??=DateTimeOffset.UtcNow;n.Version=Guid.NewGuid();
        db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=owner,Action="read-notification",ResourceType="notification",ResourceId=id.ToString(),OccurredAt=DateTimeOffset.UtcNow});
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){throw new ResourceFailure(412,"CONFLICT","Notification changed; reload before retrying.");}
        await tx.CommitAsync(ct);return new(n.Id,n.RecipientUserId,n.Title,n.Message,n.BookingReference,n.CreatedAt,"read",n.Version);
    }
}
