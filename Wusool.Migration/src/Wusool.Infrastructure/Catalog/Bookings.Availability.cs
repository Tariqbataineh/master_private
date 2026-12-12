using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Bookings;

namespace Wusool.Infrastructure.Catalog;
public sealed partial class Bookings
{
 public async Task<object> TrackingAsync(Wusool.Application.Bookings.BookingActor actor,Guid id,CancellationToken ct)
 {
  if(actor.Role!="User")throw new ResourceFailure(403,"FORBIDDEN","User self-context required.");
  var b=await GetAsync(actor,id,ct);
  var history=await db.Set<BookingEvent>().AsNoTracking().Where(e=>e.BookingId==id).OrderBy(e=>e.At).Select(e=>new Wusool.Application.Bookings.BookingHistory(e.Id,e.Event,e.From,e.To,e.Reason,e.At)).ToListAsync(ct);
  var entry=await db.QueueEntries.AsNoTracking().Where(q=>q.BookingId==id&&q.UserId==actor.Id&&q.BranchId==b.BranchId).OrderByDescending(q=>q.JoinedAt).Select(q=>new{q.Id,q.Number,q.State,q.JoinedAt,q.CalledAt,q.FinishedAt,q.TicketServiceId}).FirstOrDefaultAsync(ct);
  object? queue=null;if(entry is not null){var ahead=await db.QueueEntries.AsNoTracking().CountAsync(q=>q.BranchId==b.BranchId&&q.TicketServiceId==entry.TicketServiceId&&q.State=="waiting"&&q.JoinedAt<entry.JoinedAt,ct);queue=new{number=entry.Number,position=entry.State=="waiting"?(int?)(ahead+1):null,ahead,called=entry.CalledAt!=null,estimatedMinutes=(int?)null,status=entry.State};}
  var start=Appointment(b.Date,b.Time);var now=Now;var sameDay=JordanDay(now)==DateOnly.ParseExact(b.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture);
  return new{booking=new{b.Id,b.UserId,b.OrganizationId,b.BranchId,b.ServiceId,b.Reference,b.Date,b.Time,b.TimeZone,b.DurationMinutes,b.BufferMinutes,b.RequiresAssistant,b.Purpose,b.GuidanceMethod,b.BranchName,b.ServiceName,b.Address,b.City,b.Latitude,b.Longitude,b.Status,b.JourneyState,b.Revision,b.Version,b.CreatedAt,b.UpdatedAt,b.AppointmentProposal,journeyHistory=history},branch=new{id=b.BranchId,name=b.BranchName,branchName=b.BranchName,address=b.Address,city=b.City,latitude=b.Latitude,longitude=b.Longitude},queue,canDepart=!b.ScheduleBlocked&&b.AppointmentProposal==null&&b.Status=="confirmed"&&b.JourneyState=="not-started"&&sameDay&&now>=start.AddHours(-2)&&now<=start.AddMinutes(30),canArrive=!b.ScheduleBlocked&&b.Status=="confirmed"&&b.JourneyState=="on-the-way"&&sameDay&&now<=start.AddMinutes(30)};
 }
 public async Task<Wusool.Application.Bookings.BookingData> GuidanceAsync(Wusool.Application.Bookings.BookingActor actor,Guid id,Guid expected,string method,CancellationToken ct)
 {
  if(actor.Role!="User")throw new ResourceFailure(403,"FORBIDDEN","User self-context required.");if(method is not("text" or "voice" or "both"))throw Invalid("VALIDATION_ERROR","Invalid guidance method.");
  var b=await Owned(actor,id,ct);if(b.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Booking changed.");if(b.Status is "completed" or "cancelled" or "no-show")throw Closed();b.GuidanceMethod=method;CommitEvent(actor,b,"guidance-changed",b.JourneyState,"User changed guidance method");await db.SaveChangesAsync(ct);return Dto(b);
 }
 public async Task<object> AvailabilityAsync(string owner,Guid branch,Guid service,string date,bool assistant,CancellationToken ct,Guid? excludeBookingId=null)
 {
  if(excludeBookingId is Guid exclude&&!await db.Set<Booking>().AsNoTracking().AnyAsync(b=>b.Id==exclude&&b.UserId==owner&&!b.IsDeleted&&b.BranchId==branch&&b.ServiceId==service&&(b.Status=="pending"||b.Status=="confirmed"&&!b.RequiresAssistant&&b.JourneyState=="not-started"),ct))throw new ResourceFailure(404,"NOT_FOUND","Owned reschedulable booking required.");
  if(!DateOnly.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day))throw Invalid("INVALID_DATE","Choose a valid date.");
  if(day<JordanDay(Now))return new{slots=Array.Empty<string>(),reason="APPOINTMENT_PASSED",externalBooking=false};
  var b=await CatalogReader.Published(db).SingleOrDefaultAsync(x=>x.Id==branch,ct)??throw new ResourceFailure(404,"NOT_FOUND","Published branch unavailable.");
  object Closed(string reason)=>new{slots=Array.Empty<string>(),reason,externalBooking=false};
  if(!b.BookingEnabled)return Closed("BRANCH_BOOKING_DISABLED");
  var s=await db.Set<TicketService>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==service&&x.BranchId==branch&&!x.IsRemoved&&x.Active&&x.Available&&x.IsPublished&&x.Status=="published",ct);
  if(s?.ConfiguredById is null||s.DurationMinutes is null||s.Capacity is null||s.BufferMinutes is null)return Closed("SERVICE_UNAVAILABLE");
  if(!await subscriptions.AllowsAsync(b.OrganizationId,"bookingManagement",ct))return Closed("ENTITLEMENT_REQUIRED");
  // All visits must fit approved hours; advance window is for assisted visits only.
  if(b.OperatingScheduleId is null)return Closed("HOURS_UNAVAILABLE");
  var plans=await ServiceSchedules.Load(db,b.Id,new[]{b.OperatingScheduleId,s.OperatingScheduleId}.OfType<Guid>(),ct);
  var plan=plans[b.OperatingScheduleId.Value];var own=s.OperatingScheduleId is Guid key?plans[key]:null;
  if(!Enumerable.Range(0,96).Any(i=>Allows(plan,day,i*15,s.DurationMinutes.Value+s.BufferMinutes.Value)&&ServiceSchedules.Allows(own,day,i*15,s.DurationMinutes.Value+s.BufferMinutes.Value)))return Closed("OUTSIDE_HOURS");
  var startDay=Appointment(date,"00:00");var endDay=Appointment(day.AddDays(1).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),"00:00");var now=Now;
  var rows=await db.Set<Booking>().AsNoTracking().Where(x=>!x.IsDeleted&&x.Id!=excludeBookingId&&Active.Contains(x.Status)&&x.StartsAt<endDay&&x.EndsAt>startDay&&(x.BranchId==branch||x.UserId==owner)&&(x.Status!="pending"||x.HoldExpiresAt==null||x.HoldExpiresAt>now)).Select(x=>new{x.ServiceId,x.RequiresAssistant,x.StartsAt,x.EndsAt,IsOwner=x.UserId==owner,IsBranch=x.BranchId==branch,x.Status}).ToListAsync(ct);
  var occupied=rows.Where(x=>x.IsBranch&&x.Status!="waitlisted").Select(x=>new Occupied(x.ServiceId,x.RequiresAssistant,x.StartsAt,x.EndsAt)).ToArray();var slots=new List<string>();
  for(int minute=0;minute<1440;minute+=15)
  {
   var start=Appointment(date,new TimeOnly(minute/60,minute%60).ToString("HH:mm",CultureInfo.InvariantCulture));var end=start.AddMinutes(s.DurationMinutes.Value+s.BufferMinutes.Value);
   if(start<=Now||assistant&&(b.MinAdvanceMinutes is int notice&&start-now<TimeSpan.FromMinutes(notice)||b.MaxAdvanceDays is int horizon&&start-now>TimeSpan.FromDays(horizon) )||!Allows(plan,day,minute,s.DurationMinutes.Value+s.BufferMinutes.Value)||!ServiceSchedules.Allows(own,day,minute,s.DurationMinutes.Value+s.BufferMinutes.Value))continue;
   if(rows.Any(x=>x.IsOwner&&x.StartsAt<end&&x.EndsAt>start))continue;
   var overlap=occupied.Where(x=>x.Start<end&&x.End>start).ToArray();
   if(Peak(overlap.Where(x=>x.ServiceId==s.Id).ToArray(),start)>=s.Capacity||b.Capacity is int cap&&Peak(overlap,start)>=cap)continue;
   if(assistant&&(AssistCapacity(b.AssistanceCapacity)<1||Peak(overlap.Where(x=>x.Assistant).ToArray(),start)>=AssistCapacity(b.AssistanceCapacity)))continue;
   slots.Add(new TimeOnly(minute/60,minute%60).ToString("HH:mm"));
  }
  var checkedAt=Now;slots.RemoveAll(t=>Appointment(date,t)<=checkedAt);
  return new{slots,reason=slots.Count==0?(day<JordanDay(checkedAt)?"APPOINTMENT_PASSED":"NO_AVAILABILITY"):null,externalBooking=false};
 }
}

