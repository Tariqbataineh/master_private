using Microsoft.EntityFrameworkCore;
using Wusool.Application.Bookings;
using Wusool.Domain.Bookings;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed class BookingHoursImpact(WusoolDbContext db,TimeProvider clock):IBookingHoursImpact
{
    public async Task<IReadOnlyList<Guid>> ReconcileAsync(BookingActor actor,Guid branch,Guid schedule,CancellationToken ct)
    {
        if(db.Database.CurrentTransaction is null)throw new InvalidOperationException("Booking impact must share the operating-hours transaction.");
        var plan=await db.Set<OperatingSchedule>().AsNoTracking().Include(p=>p.Week).ThenInclude(d=>d.Periods).Include(p=>p.SpecialDays).ThenInclude(d=>d.Periods).Include(p=>p.Closures).AsSplitQuery().SingleAsync(p=>p.Id==schedule&&p.BranchId==branch,ct);
        var now=clock.GetUtcNow();var rows=await db.Set<Booking>().Where(b=>b.BranchId==branch&&!b.IsDeleted&&b.StartsAt>now&&(b.Status=="pending"||b.Status=="confirmed"||b.Status=="in-progress")).ToListAsync(ct);var affected=new List<Guid>();var serviceIds=rows.Select(b=>b.ServiceId).Distinct().ToArray();var links=await db.Set<TicketService>().AsNoTracking().Where(s=>s.BranchId==branch&&serviceIds.Contains(s.Id)).Select(s=>new{s.Id,s.OperatingScheduleId}).ToDictionaryAsync(s=>s.Id,s=>s.OperatingScheduleId,ct);var ownPlans=await ServiceSchedules.Load(db,branch,links.Values.OfType<Guid>(),ct);
        foreach(var b in rows){
            var minute=int.Parse(b.Time[..2],System.Globalization.CultureInfo.InvariantCulture)*60+int.Parse(b.Time[3..],System.Globalization.CultureInfo.InvariantCulture);
            // The active hours.js impact contract checks the recorded visit duration.
            // Reservation/approval continues checking duration PLUS preparation buffer.
            var own=links.GetValueOrDefault(b.ServiceId) is Guid key?ownPlans[key]:null;var conflict=b.RequiresAssistant&&(!Bookings.Allows(plan,b.Date,minute,b.DurationMinutes)||!ServiceSchedules.Allows(own,b.Date,minute,b.DurationMinutes+b.BufferMinutes));if(!conflict&&!b.ScheduleConflict)continue;
            b.ScheduleConflict=conflict;b.ScheduleConflictAt=conflict?now:null;b.Revision++;b.Version=Guid.NewGuid();b.UpdatedAt=now;if(conflict)affected.Add(b.Id);
            var title=conflict?"Working hours changed":"Working hours fit your booking";
            var message=conflict?"Your booking "+b.Reference+" is outside the newly approved hours. The organization will contact you to agree a new time.":b.Reference+" now fits the approved schedule.";
            db.Add(new UserNotification{Id=Guid.NewGuid(),OwnerId=b.UserId,Title=title,Message=message,BookingReference=b.Id.ToString(),CreatedAt=now,Version=Guid.NewGuid()});
            if(conflict)db.Add(new OrganizationNotification{Id=Guid.NewGuid(),OrganizationId=b.OrganizationId,BranchId=branch,CreatedById=actor.Id,Type="visit",Title="Booking needs rescheduling",Message=b.Reference+" conflicts with approved working hours. Review it; no automatic cancellation occurred.",CreatedAt=now,Version=Guid.NewGuid()});
            db.Add(new BookingEvent{Id=Guid.NewGuid(),BookingId=b.Id,ActorId=actor.Id,ActorRole=actor.Role,Event=conflict?"schedule-conflict":"schedule-restored",From=b.JourneyState,To=b.JourneyState,Reason=title,At=now});
            db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor.Id,Action=conflict?"booking-schedule-conflict":"booking-schedule-restored",ResourceType="booking",ResourceId=b.Id.ToString(),OccurredAt=now});
        }
        return affected;
    }
}
