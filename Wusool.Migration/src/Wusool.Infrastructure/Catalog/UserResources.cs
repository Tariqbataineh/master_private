using System.Data;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed class UserResources(WusoolDbContext db):IUserResources
{
    public async Task<SavedPlaces> SavedAsync(string owner,CancellationToken ct)=>new(await db.Set<UserSavedPlace>().AsNoTracking().Where(s=>s.UserId==owner).OrderBy(s=>s.BranchId).Select(s=>s.BranchId).ToListAsync(ct));
    public async Task<SavedPlaces> SetSavedAsync(string owner,Guid branch,bool saved,CancellationToken ct)
    {
        // Serialize duplicate insert/delete with publication validation and audit.
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(saved&&!await CatalogReader.Published(db).AnyAsync(b=>b.Id==branch,ct))throw new ResourceFailure(404,"INVALID_REFERENCE","A published branch is required.");
        var row=await db.Set<UserSavedPlace>().SingleOrDefaultAsync(s=>s.UserId==owner&&s.BranchId==branch,ct);
        if(saved&&row is null)db.Add(new UserSavedPlace{UserId=owner,BranchId=branch});
        else if(!saved&&row is not null)db.Remove(row);
        if((saved&&row is null)||(!saved&&row is not null))db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=owner,Action=saved?"save-place":"unsave-place",ResourceType="branch",ResourceId=branch.ToString(),OccurredAt=DateTimeOffset.UtcNow});
        await db.SaveChangesAsync(ct);var result=await SavedAsync(owner,ct);await tx.CommitAsync(ct);return result;
    }
    public async Task<CatalogPage<NotificationData>> NotificationsAsync(string owner,int page,int pageSize,CancellationToken ct)
    {
        var q=db.Set<UserNotification>().AsNoTracking().Where(n=>n.OwnerId==owner);
        var total=await q.CountAsync(ct);
        var rows=await q.OrderByDescending(n=>n.CreatedAt).ThenBy(n=>n.Id).Skip((page-1)*pageSize).Take(pageSize)
            .Select(n=>new NotificationData(n.Id,n.OwnerId,n.Title,n.Message,n.BookingReference,n.CreatedAt,n.ReadAt==null?"unread":"read",n.Version)).ToListAsync(ct);
        return new(rows,total,page,pageSize);
    }
    public async Task<NotificationData> ReadNotificationAsync(string owner,Guid id,Guid expected,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var n=await db.Set<UserNotification>().SingleOrDefaultAsync(n=>n.Id==id&&n.OwnerId==owner,ct)??throw new ResourceFailure(404,"NOT_FOUND","Notification not found.");
        if(n.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Notification changed; reload before retrying.");
        n.ReadAt??=DateTimeOffset.UtcNow;n.Version=Guid.NewGuid();
        db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=owner,Action="read-notification",ResourceType="notification",ResourceId=id.ToString(),OccurredAt=DateTimeOffset.UtcNow});
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateConcurrencyException){throw new ResourceFailure(412,"CONFLICT","Notification changed; reload before retrying.");}
        await tx.CommitAsync(ct);return new(n.Id,n.OwnerId,n.Title,n.Message,n.BookingReference,n.CreatedAt,"read",n.Version);
    }
}
