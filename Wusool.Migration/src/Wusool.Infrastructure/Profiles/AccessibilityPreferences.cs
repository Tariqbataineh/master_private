using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Profiles;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Profiles;

/// <summary>Accessibility section of the shared UserPreferences row; AccessibilityVersion null = never saved.</summary>
public sealed class AccessibilityPreferences(WusoolDbContext db):IAccessibilityPreferences
{
    public async Task<AccessibilityData> GetAsync(string owner,CancellationToken ct)=>
        await db.Set<UserPreferences>().AsNoTracking().Where(p=>p.UserId==owner&&p.AccessibilityVersion!=null).Select(p=>new AccessibilityData(true,new(p.Size!,p.Contrast,p.Motion,p.Focus,p.Magnify),p.AccessibilityVersion)).SingleOrDefaultAsync(ct)
        ??new(false,new("normal",false,false,false,false),null); // Original UI defaults, explicitly not a persisted record.
    public async Task<AccessibilityData> SaveAsync(string owner,AccessibilitySettings value,bool create,Guid? expected,CancellationToken ct)
    {
        if(value.Size is not ("normal" or "large" or "xlarge"))throw new ResourceFailure(400,"VALIDATION_ERROR","Unsupported font size.");
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var p=await db.Set<UserPreferences>().SingleOrDefaultAsync(p=>p.UserId==owner,ct);
        var saved=p?.AccessibilityVersion is not null;
        if(create&&saved)throw new ResourceFailure(409,"CONFLICT","Preferences already exist; reload.");
        if(!create&&!saved)throw new ResourceFailure(404,"NOT_FOUND","No saved preferences exist.");
        if(!create&&p!.AccessibilityVersion!=expected)throw new ResourceFailure(412,"CONFLICT","Preferences changed; reload before saving.");
        var now=DateTimeOffset.UtcNow;
        if(p is null){p=new(){UserId=owner,CreatedAt=now};db.Add(p);}
        p.Size=value.Size;p.Contrast=value.Contrast;p.Motion=value.Motion;p.Focus=value.Focus;p.Magnify=value.Magnify;p.AccessibilityVersion=Guid.NewGuid();p.UpdatedAt=now;
        db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=owner,Action="save-accessibility-preferences",ResourceType="user-preferences",ResourceId=owner,OccurredAt=now});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(true,value,p.AccessibilityVersion);
    }
}
