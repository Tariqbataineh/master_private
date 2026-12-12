using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Billing;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed class BranchHours(WusoolDbContext db,IOrganizationAccess access,ISubscriptions subscriptions,Wusool.Application.Bookings.IBookingHoursImpact impact):IBranchHours
{
    private static readonly string[] Days=["sunday","monday","tuesday","wednesday","thursday","friday","saturday"];
    private static ResourceFailure Invalid()=>new(400,"VALIDATION_ERROR","Provide all seven days, valid non-overlapping operating periods, and unique valid special dates/closures.");
    private static ResourceFailure Stale()=>new(412,"STALE_SCHEDULE","Hours or the pending request changed; reload before saving.");
    private static string Clock(int minutes)=>$"{minutes/60:00}:{minutes%60:00}";
    private static int Minutes(string text)
    {if(!TimeOnly.TryParseExact(text,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out var time)||text.Length!=5)throw Invalid();return time.Hour*60+time.Minute;}
    private static DateOnly Date(string text)
    {if(!DateOnly.TryParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))throw Invalid();return date;}
    private static HoursDay Day(HoursDay input)
    {
        if(!input.IsOpen)return new(false,"","",null);
        if(input.Periods is {Count:0})throw Invalid();
        var periods=input.Periods is {Count:>0}?input.Periods:[new HoursPeriod(input.OpenTime,input.CloseTime)];
        if(periods.Count>100)throw Invalid();
        var ordered=periods.Select(p=>(Open:Minutes(p.OpenTime),Close:Minutes(p.CloseTime))).OrderBy(p=>p.Open).ToArray();
        if(ordered.Any(p=>p.Open>=p.Close)||ordered.Where((p,i)=>i>0&&p.Open<ordered[i-1].Close).Any())throw Invalid();
        return new(true,Clock(ordered[0].Open),Clock(ordered[^1].Close),ordered.Select(p=>new HoursPeriod(Clock(p.Open),Clock(p.Close))).ToArray());
    }
    public static HoursInput Normalize(HoursInput input)
    {
        if(input.WorkingHours.Count!=7||input.SpecialHours.Count>366||input.ClosedDates.Count>366)throw Invalid();
        var week=new Dictionary<string,HoursDay>(StringComparer.Ordinal);
        foreach(var day in input.WorkingHours){var key=day.Key.ToLowerInvariant();if(!Days.Contains(key)||!week.TryAdd(key,Day(day.Value)))throw Invalid();}
        var special=new List<HoursSpecial>();var dates=new HashSet<DateOnly>();
        foreach(var item in input.SpecialHours){if(!dates.Add(Date(item.Date))||item.Status is not("closed" or "custom")||item.Note.Length>300)throw Invalid();var value=Day(new(item.Status=="custom",item.OpenTime,item.CloseTime,item.Periods));special.Add(new(item.Date,item.Status,value.OpenTime,value.CloseTime,value.Periods,item.Note.Trim()));}
        var closures=input.ClosedDates.Select(Date).ToArray();if(closures.Length!=closures.Distinct().Count())throw Invalid();
        return new(Days.ToDictionary(d=>d,d=>week[d]),special.OrderBy(s=>s.Date,StringComparer.Ordinal).ToArray(),closures.Order().Select(d=>d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)).ToArray());
    }
    internal static OperatingSchedule Plan(string actor,Guid branch,HoursInput normalized)
    {
        var plan=new OperatingSchedule{Id=Guid.NewGuid(),BranchId=branch,CreatedById=actor,CreatedAt=DateTimeOffset.UtcNow,ContentHash=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(normalized))};
        for(var i=0;i<7;i++){var day=normalized.WorkingHours[Days[i]];var row=new WeeklyHours{ScheduleId=plan.Id,Day=i,IsOpen=day.IsOpen};if(day.IsOpen)foreach(var p in day.Periods!.Select((p,n)=>(p,n)))row.Periods.Add(new(){ScheduleId=plan.Id,Day=i,Position=p.n,OpenMinute=Minutes(p.p.OpenTime),CloseMinute=Minutes(p.p.CloseTime)});plan.Week.Add(row);}
        foreach(var special in normalized.SpecialHours){var row=new SpecialHours{Id=Guid.NewGuid(),ScheduleId=plan.Id,Date=Date(special.Date),IsClosed=special.Status=="closed",Note=special.Note};if(!row.IsClosed)foreach(var p in special.Periods!.Select((p,n)=>(p,n)))row.Periods.Add(new(){SpecialHoursId=row.Id,Position=p.n,OpenMinute=Minutes(p.p.OpenTime),CloseMinute=Minutes(p.p.CloseTime)});plan.SpecialDays.Add(row);}
        foreach(var date in normalized.ClosedDates)plan.Closures.Add(new(){ScheduleId=plan.Id,Date=Date(date)});return plan;
    }
    private static HoursDay DayDto(bool open,IEnumerable<(int Open,int Close)> values)
    {var rows=values.Select(p=>new HoursPeriod(Clock(p.Open),Clock(p.Close))).ToArray();return !open?new(false,"","",null):new(true,rows[0].OpenTime,rows[^1].CloseTime,rows);}
    internal static HoursInput Dto(OperatingSchedule plan)=>new(
        plan.Week.OrderBy(d=>d.Day).ToDictionary(d=>Days[d.Day],d=>DayDto(d.IsOpen,d.Periods.OrderBy(p=>p.Position).Select(p=>(p.OpenMinute,p.CloseMinute)))),
        plan.SpecialDays.OrderBy(d=>d.Date).Select(d=>{var value=DayDto(!d.IsClosed,d.Periods.OrderBy(p=>p.Position).Select(p=>(p.OpenMinute,p.CloseMinute)));return new HoursSpecial(d.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),d.IsClosed?"closed":"custom",value.OpenTime,value.CloseTime,value.Periods,d.Note);}).ToArray(),
        plan.Closures.OrderBy(d=>d.Date).Select(d=>d.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)).ToArray());
    private async Task<Branch> Owned(ManagementActor actor,Guid id,bool tracking,CancellationToken ct)
    {
        var q=db.Set<Branch>().Where(b=>b.Id==id&&!b.IsDeleted&&!b.Organization.IsDeleted);
        if(!actor.IsAdmin){var scope=await access.ContextAsync(actor.UserId,ct)??throw new ResourceFailure(403,"REPRESENTATIVE_REQUIRED","A single live organization membership is required.");if(scope.OrganizationStatus is not("active" or "pending" or "rejected")||!scope.AllBranches&&!scope.BranchIds.Contains(id))throw new ResourceFailure(404,"NOT_FOUND","Branch unavailable.");q=q.Where(b=>b.OrganizationId==scope.OrganizationId);}
        return await(tracking?q:q.AsNoTracking()).SingleOrDefaultAsync(ct)??throw new ResourceFailure(404,"NOT_FOUND","Branch unavailable.");
    }
    private async Task CanWrite(ManagementActor actor,Branch branch,CancellationToken ct)
    {if(!actor.IsAdmin&&(!await access.AllowsAsync(actor.UserId,branch.OrganizationId,branch.Id,"serviceManagement",ct)||!await subscriptions.AllowsAsync(branch.OrganizationId,"serviceManagement",ct)))throw new ResourceFailure(403,"ENTITLEMENT_REQUIRED","Approved membership, branch scope, service permission and active entitlement are required.");}
    private async Task<HoursView> ReadView(ManagementActor actor,Guid branchId,CancellationToken ct)
    {
        var branch=await Owned(actor,branchId,false,ct);
        var pending=await db.Set<HoursChangeRequest>().AsNoTracking().SingleOrDefaultAsync(r=>r.BranchId==branchId&&r.Status=="pending",ct);
        var ids=new[]{branch.OperatingScheduleId,pending?.ProposedScheduleId}.Where(id=>id.HasValue).Select(id=>id!.Value).Distinct().ToArray();
        // Six bounded split queries for the complete required schedule graphs avoid
        // multiplying weekly periods by hundreds of special dates and closures.
        // Both current and proposed plans are fetched together, never per row.
        var plans=ids.Length==0?new List<OperatingSchedule>():await db.Set<OperatingSchedule>().AsNoTracking().Where(p=>p.BranchId==branchId&&ids.Contains(p.Id))
            .Include(p=>p.Week).ThenInclude(d=>d.Periods).Include(p=>p.SpecialDays).ThenInclude(d=>d.Periods).Include(p=>p.Closures).AsSplitQuery().ToListAsync(ct);
        var current=branch.OperatingScheduleId is Guid key?plans.Single(p=>p.Id==key):null;
        var proposal=pending is null?null:new HoursPending(pending.Id,pending.Status,pending.Revision,pending.Version,Dto(plans.Single(p=>p.Id==pending.ProposedScheduleId)),pending.Reason);
        return new(branchId,branch.HoursRevision,current is not null,current is null?new(Days.ToDictionary(d=>d,_=>new HoursDay(false,"","",null)),[],[]):Dto(current),proposal,branch.Version);
    }
    public async Task<HoursView> GetAsync(ManagementActor actor,Guid branch,CancellationToken ct)
    {await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var view=await ReadView(actor,branch,ct);await tx.CommitAsync(ct);return view;}
    private void Audit(ManagementActor actor,string action,Guid branch,string? reason)=>db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor.UserId,Action=action,ResourceType="branch-hours",ResourceId=branch.ToString(),Reason=reason,OccurredAt=DateTimeOffset.UtcNow});
    public async Task<HoursSaved> SaveAsync(ManagementActor actor,Guid branchId,Guid expected,long hoursRevision,long? pendingRevision,HoursInput input,string? reason,CancellationToken ct)
    {
        var normalized=Normalize(input);if(reason?.Length>500)throw Invalid();var plan=Plan(actor.UserId,branchId,normalized);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var branch=await Owned(actor,branchId,true,ct);await CanWrite(actor,branch,ct);
        if(branch.Version!=expected||branch.HoursRevision!=hoursRevision)throw Stale();
        var pending=await db.Set<HoursChangeRequest>().SingleOrDefaultAsync(r=>r.BranchId==branchId&&r.Status=="pending",ct);
        if(pending is not null){
            if(pending.Revision!=pendingRevision||pending.BaseHoursRevision!=branch.HoursRevision)throw Stale();
            var oldHash=await db.Set<OperatingSchedule>().AsNoTracking().Where(p=>p.Id==pending.ProposedScheduleId).Select(p=>p.ContentHash).SingleAsync(ct);
            if(CryptographicOperations.FixedTimeEquals(oldHash,plan.ContentHash)){var unchanged=await ReadView(actor,branchId,ct);await tx.CommitAsync(ct);return new(unchanged,"pending",false);}
        }
        if(pending is null&&branch.OperatingScheduleId is Guid currentId){var oldHash=await db.Set<OperatingSchedule>().AsNoTracking().Where(p=>p.Id==currentId).Select(p=>p.ContentHash).SingleAsync(ct);if(CryptographicOperations.FixedTimeEquals(oldHash,plan.ContentHash)){var unchanged=await ReadView(actor,branchId,ct);await tx.CommitAsync(ct);return new(unchanged,"unchanged",false);}}
        var initialDraft=branch.Status=="draft"&&branch.ApprovedAt is null;
        db.Add(plan);branch.Version=Guid.NewGuid();
        string status;
        if(initialDraft||actor.IsAdmin){branch.OperatingScheduleId=plan.Id;branch.HoursRevision++;status="approved";if(pending is not null){pending.Status="superseded";pending.Version=Guid.NewGuid();pending.Revision++;pending.ReviewedById=actor.UserId;pending.ReviewedAt=DateTimeOffset.UtcNow;pending.ReviewReason="An authorized directly applied schedule replaced this proposal.";}}
        else{
            status="pending";
            if(pending is null){pending=new(){Id=Guid.NewGuid(),BranchId=branchId,BeforeScheduleId=branch.OperatingScheduleId,BaseHoursRevision=branch.HoursRevision,Revision=0,RequestedById=actor.UserId,CreatedAt=DateTimeOffset.UtcNow,Status="pending"};db.Add(pending);}
            pending.ProposedScheduleId=plan.Id;pending.Reason=reason?.Trim();pending.Revision++;pending.Version=Guid.NewGuid();
        }
        Audit(actor,initialDraft?"save-initial-draft-hours":"request-hours-change",branchId,reason);await db.SaveChangesAsync(ct);if(initialDraft||actor.IsAdmin){await impact.ReconcileAsync(new(actor.UserId,actor.IsAdmin?"Admin":"Organization"),branchId,plan.Id,ct);await db.SaveChangesAsync(ct);}var view=await ReadView(actor,branchId,ct);await tx.CommitAsync(ct);return new(view,status,initialDraft||actor.IsAdmin);
    }
    public async Task<HoursPending> ReviewAsync(ManagementActor actor,Guid id,Guid expected,string decision,string reason,CancellationToken ct)
    {
        if(!actor.IsAdmin)throw new ResourceFailure(403,"FORBIDDEN","Administrator review is required.");if(decision is not("approved" or "rejected")||reason.Length>500||decision=="rejected"&&string.IsNullOrWhiteSpace(reason))throw Invalid();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var request=await db.Set<HoursChangeRequest>().SingleOrDefaultAsync(r=>r.Id==id,ct)??throw new ResourceFailure(404,"NOT_FOUND","Hours request unavailable.");
        if(request.Status!="pending"||request.Version!=expected)throw Stale();var branch=await Owned(actor,request.BranchId,true,ct);if(branch.HoursRevision!=request.BaseHoursRevision)throw Stale();
        if(decision=="approved"){branch.OperatingScheduleId=request.ProposedScheduleId;branch.HoursRevision++;await impact.ReconcileAsync(new(actor.UserId,"Admin"),branch.Id,request.ProposedScheduleId,ct);}
        branch.Version=Guid.NewGuid();request.Status=decision;request.ReviewReason=reason.Trim();request.ReviewedAt=DateTimeOffset.UtcNow;request.ReviewedById=actor.UserId;request.Revision++;request.Version=Guid.NewGuid();
        Audit(actor,"review-hours-"+decision,branch.Id,reason);await db.SaveChangesAsync(ct);
        var plan=await db.Set<OperatingSchedule>().AsNoTracking().Include(p=>p.Week).ThenInclude(d=>d.Periods).Include(p=>p.SpecialDays).ThenInclude(d=>d.Periods).Include(p=>p.Closures).AsSplitQuery().SingleAsync(p=>p.Id==request.ProposedScheduleId,ct);
        var result=new HoursPending(request.Id,request.Status,request.Revision,request.Version,Dto(plan),request.Reason);await tx.CommitAsync(ct);return result;
    }
}
