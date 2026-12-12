using System.Data;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Billing;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed partial class TicketServices(WusoolDbContext db,IOrganizationAccess access,ISubscriptions subscriptions,Wusool.Application.Bookings.IBookingHoursImpact impact):ITicketServices
{
    private static ResourceFailure Invalid()=>new(400,"VALIDATION_ERROR","Check service names, configuration, verification source, fee and required documents.");
    private async Task<Branch> Branch(ManagementActor? actor,Guid id,bool tracking,CancellationToken ct)
    {
        IQueryable<Branch> q;
        if(actor is null)q=CatalogReader.Published(db);
        else{
            q=db.Set<Branch>().Where(b=>!b.IsDeleted&&!b.Organization.IsDeleted);
            if(!actor.IsAdmin){var scope=await access.ContextAsync(actor.UserId,ct)??throw new ResourceFailure(403,"REPRESENTATIVE_REQUIRED","A live representative assignment is required.");if(scope.OrganizationStatus is not("active" or "pending" or "rejected")||!scope.AllBranches&&!scope.BranchIds.Contains(id))throw new ResourceFailure(404,"NOT_FOUND","Branch unavailable.");q=q.Where(b=>b.OrganizationId==scope.OrganizationId);}
        }
        return await(tracking?q:q.AsNoTracking()).SingleOrDefaultAsync(b=>b.Id==id,ct)??throw new ResourceFailure(404,"NOT_FOUND","Branch unavailable.");
    }
    private async Task CanWrite(ManagementActor actor,Branch b,CancellationToken ct)
    {if(!actor.IsAdmin&&(!await access.AllowsAsync(actor.UserId,b.OrganizationId,b.Id,"serviceManagement",ct)||!await subscriptions.AllowsAsync(b.OrganizationId,"serviceManagement",ct)))throw new ResourceFailure(403,"ENTITLEMENT_REQUIRED","Service permission, approved membership, branch scope and an active entitlement are required.");}
    private async Task<TicketServiceList> Read(Branch branch,bool manage,bool published,CancellationToken ct)
    {
        var q=db.Set<TicketService>().AsNoTracking().Where(s=>s.BranchId==branch.Id&&!s.IsRemoved);
        if(!manage)q=q.Where(s=>s.Active&&s.IsPublished&&s.Status=="published");
        if(!manage&&!published)q=q.Where(s=>s.Available&&s.DurationMinutes!=null&&s.Capacity!=null&&s.BufferMinutes!=null);
        var allowed=await subscriptions.AllowsAsync(branch.OrganizationId,"bookingManagement",ct);
        var values=await q.OrderBy(s=>s.Name).ThenBy(s=>s.Id).Select(s=>new TicketServiceData(s.Id,s.BranchId,s.OrganizationId,s.Name,s.Description,s.Category,s.Instructions,s.RequiredDocuments.OrderBy(d=>d.Position).Select(d=>d.Name).ToList(),s.DurationMinutes,s.Capacity,s.BufferMinutes,s.Active,s.Available,s.IsPublished,s.Status,s.SourceUrl,s.VerificationStatus,s.VerifiedAt,s.Fee,s.Currency,false,s.Version,false,null)).ToListAsync(ct);
        var rows=values.Select(s=>{var reason=!s.Active||!s.Available||!s.IsPublished||s.Status!="published"||s.DurationMinutes is null||s.Capacity is null||s.BufferMinutes is null?"SERVICE_UNAVAILABLE":!branch.BookingEnabled?"BRANCH_BOOKING_DISABLED":branch.OperatingScheduleId is null?"HOURS_UNAVAILABLE":!allowed?"SUBSCRIPTION_RESTRICTED":null;return s with{BookingEligible=reason is null,UnbookableReason=reason};}).ToArray();
        return new(await Enrich(branch.Id,rows,ct),branch.Version);
    }
    public async Task<TicketServiceList> ReadAsync(ManagementActor? actor,Guid branch,bool publishedOnly,CancellationToken ct)
    {await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var b=await Branch(actor,branch,false,ct);var result=await Read(b,actor is not null,publishedOnly,ct);await tx.CommitAsync(ct);return result;}
    private static void Validate(IReadOnlyList<TicketServiceEdit> items)
    {
        if(items.Count>50)throw Invalid();var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var ids=new HashSet<Guid>();
        foreach(var s in items){ValidateExtras(s);
            if(s.Name.Trim().Length is <2 or >120||s.Description.Trim().Length>500||s.Category?.Length>200||(s.Active&&!names.Add(CatalogLimits.Key(s.Name)))||s.Id is Guid key&&!ids.Add(key)||s.Status is not("draft" or "published" or "archived" or "disabled")||s.RequiredDocuments.Count>100||s.RequiredDocuments.Any(d=>string.IsNullOrWhiteSpace(d)||d.Length>500))throw Invalid();
            var optional=s.Status=="draft"||!s.Active||!s.Available||!s.IsPublished;
            if((!optional&&(s.DurationMinutes is null||s.Capacity is null||s.BufferMinutes is null))||s.DurationMinutes is <15 or >120||s.Capacity is <1 or >100||s.BufferMinutes is <0 or >120)throw Invalid();
            var source=s.SourceUrl?.Trim();if(source is {Length:>0}&&(source.Length>2048||!Uri.TryCreate(source,UriKind.Absolute,out var url)||url.Scheme is not("http" or "https")||url.UserInfo.Length!=0))throw Invalid();
            if(s.VerificationStatus is not("unknown" or "pending" or "official-source" or "institution-confirmed")||s.VerificationStatus is "official-source" or "institution-confirmed"&&(string.IsNullOrEmpty(source)||s.VerifiedAt is null))throw Invalid();
            if(s.Fee is <0||s.Fee is decimal fee&&(decimal.Round(fee,10)!=fee||fee>=1000000000000000000m||string.IsNullOrEmpty(source)||s.VerificationStatus is not("official-source" or "institution-confirmed")))throw Invalid();
            if(s.Currency is {Length:>0}&&(s.Currency.Length!=3||s.Currency.Any(c=>c is <'A' or >'Z')))throw Invalid();
        }
    }
    public async Task<TicketServiceList> SaveAsync(ManagementActor actor,Guid branch,Guid expected,IReadOnlyList<TicketServiceEdit> items,CancellationToken ct)
    {
        Validate(items);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await CatalogLimits.LockBranch(db,branch,ct);var b=await Branch(actor,branch,true,ct);await CanWrite(actor,b,ct);if(b.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Branch/service configuration changed; reload before saving.");
        await CatalogLimits.EnsureServices(db,branch,items.Where(s=>s.Active).Select(s=>s.Name),null,ct);
        var old=await db.Set<TicketService>().Include(s=>s.RequiredDocuments).Where(s=>s.BranchId==branch&&!s.IsRemoved).ToListAsync(ct);var translationRows=await db.TicketServiceTranslations.Where(t=>old.Select(s=>s.Id).Contains(t.TicketServiceId)).ToListAsync(ct);var byId=old.ToDictionary(s=>s.Id);var retained=new HashSet<Guid>();
        var retiring=old.Where(s=>s.Active&&!items.Any(i=>i.Id==s.Id&&i.Active)).Select(s=>s.Id).ToArray();
        if(await db.Set<Wusool.Domain.Bookings.Booking>().AnyAsync(x=>retiring.Contains(x.ServiceId)&&!x.IsDeleted&&(x.Status=="pending"||x.Status=="confirmed"||x.Status=="in-progress"||x.Status=="waitlisted"),ct))throw new ResourceFailure(409,"ACTIVE_BOOKINGS","Resolve live bookings before deactivating their services; references and appointments are retained.");
        foreach(var previous in old)previous.Active=false;
        await db.SaveChangesAsync(ct); // deactivate old names before activating the replacement set
        foreach(var item in items){TicketService s;if(item.Id is Guid id){if(!byId.TryGetValue(id,out s!))throw new ResourceFailure(400,"INVALID_REFERENCE","Service identifiers must already belong to this branch.");}else{s=new(){Id=Guid.NewGuid(),BranchId=branch,OrganizationId=b.OrganizationId};db.Add(s);}retained.Add(s.Id);Extras(actor,s,item,translationRows);
            s.Name=item.Name.Trim();s.Description=item.Description.Trim();s.Category=item.Category?.Trim();s.Instructions=item.Instructions;s.DurationMinutes=item.DurationMinutes;s.Capacity=item.Capacity;s.BufferMinutes=item.BufferMinutes;s.Active=item.Active;s.Available=item.Available;s.IsPublished=item.IsPublished;s.Status=item.Status;s.SourceUrl=string.IsNullOrWhiteSpace(item.SourceUrl)?null:item.SourceUrl.Trim();s.VerificationStatus=item.VerificationStatus;s.VerifiedAt=item.VerifiedAt;s.VerifiedById=item.VerificationStatus is "official-source" or "institution-confirmed"?actor.UserId:null;s.Fee=item.Fee;s.Currency=item.Fee is null?null:string.IsNullOrEmpty(item.Currency)?"JOD":item.Currency;s.ConfiguredById=actor.UserId;s.ConfiguredAt=DateTimeOffset.UtcNow;s.Version=Guid.NewGuid();
            foreach(var document in s.RequiredDocuments.Where(d=>d.Position>=item.RequiredDocuments.Count).ToArray()){db.Remove(document);s.RequiredDocuments.Remove(document);}
            for(var i=0;i<item.RequiredDocuments.Count;i++){var row=s.RequiredDocuments.SingleOrDefault(d=>d.Position==i);if(row is null)s.RequiredDocuments.Add(new(){TicketServiceId=s.Id,Position=i,Name=item.RequiredDocuments[i]});else row.Name=item.RequiredDocuments[i];}
        }
        foreach(var removed in old.Where(s=>!retained.Contains(s.Id))){removed.IsRemoved=true;removed.Active=false;removed.Available=false;removed.IsPublished=false;removed.Version=Guid.NewGuid();}
        b.Version=Guid.NewGuid();b.UpdatedAt=DateTimeOffset.UtcNow;db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor.UserId,Action="configure-ticket-services",ResourceType="branch",ResourceId=branch.ToString(),OccurredAt=DateTimeOffset.UtcNow});
        await db.SaveChangesAsync(ct);if(b.OperatingScheduleId is Guid plan){await impact.ReconcileAsync(new(actor.UserId,actor.IsAdmin?"Admin":"Organization"),b.Id,plan,ct);await db.SaveChangesAsync(ct);}var result=await Read(b,true,false,ct);await tx.CommitAsync(ct);return result;
    }
    public async Task<(BookingPolicy Policy,Guid Version)> PolicyAsync(ManagementActor actor,Guid branch,CancellationToken ct)
    {var b=await Branch(actor,branch,false,ct);return(new(b.BookingEnabled,b.Capacity,b.AssistanceCapacity,b.MinAdvanceMinutes,b.MaxAdvanceDays,b.PendingHoldMinutes),b.Version);}
    public async Task<Guid> SavePolicyAsync(ManagementActor actor,Guid branch,Guid expected,BookingPolicy input,CancellationToken ct)
    {
        if(input.Capacity is <1||input.AssistanceCapacity is <0||input.MinAdvanceMinutes is <0||input.MaxAdvanceDays is <0||input.PendingHoldMinutes is <1 or >43200)throw Invalid();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var b=await Branch(actor,branch,true,ct);await CanWrite(actor,b,ct);if(b.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Booking policy changed; reload before saving.");
        b.BookingEnabled=input.BookingEnabled;b.Capacity=input.Capacity;b.AssistanceCapacity=input.AssistanceCapacity;b.MinAdvanceMinutes=input.MinAdvanceMinutes;b.MaxAdvanceDays=input.MaxAdvanceDays;b.PendingHoldMinutes=input.PendingHoldMinutes;b.Version=Guid.NewGuid();b.UpdatedAt=DateTimeOffset.UtcNow;
        db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor.UserId,Action="configure-booking-policy",ResourceType="branch",ResourceId=branch.ToString(),OccurredAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return b.Version;
    }
}
