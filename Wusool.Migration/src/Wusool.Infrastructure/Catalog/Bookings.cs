using System.Data;
using System.Globalization;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Billing;
using Wusool.Application.Bookings;
using Wusool.Application.Catalog;
using Wusool.Domain.Bookings;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed partial class Bookings(WusoolDbContext db,IOrganizationAccess access,ISubscriptions subscriptions,IDataProtectionProvider protection,TimeProvider clock):IBookings
{
    private readonly IDataProtector passes=protection.CreateProtector("Wusool.BookingPass.v1");
    private DateTimeOffset Now=>clock.GetUtcNow();
    private static readonly string[] Active=["pending","confirmed","in-progress","waitlisted"];
    private static ResourceFailure Invalid(string code,string message)=>new(400,code,message);
    private static ResourceFailure Closed()=>new(409,"INVALID_TRANSITION","This action is unavailable for the current booking state.");
    private static readonly Expression<Func<Booking,BookingData>> Projection=b=>new(b.Id,b.UserId,b.OrganizationId,b.BranchId,b.ServiceId,b.Reference,b.Date.ToString("yyyy-MM-dd"),b.Time,"Asia/Amman",b.DurationMinutes,b.BufferMinutes,b.RequiresAssistant,b.Purpose,b.GuidanceMethod,b.BranchName,b.ServiceName,b.Address,b.City,b.Latitude,b.Longitude,b.Status,b.JourneyState,b.Revision,b.Version,b.CreatedAt,b.UpdatedAt,b.HoldExpiresAt,b.ScheduleBlocked,b.Proposal==null?null:new AppointmentProposalData(b.Proposal.BranchId,b.Proposal.ServiceId,b.Proposal.Date.ToString("yyyy-MM-dd"),b.Proposal.Time,b.Proposal.RequiresAssistant,b.Proposal.Reason,b.Proposal.CreatedAt,b.Proposal.ExpiresAt),b.ScheduleConflict,b.ScheduleConflictAt);
    private static readonly Func<Booking,BookingData> Dto=Projection.Compile();
    private async Task<IQueryable<Booking>> Scope(BookingActor actor,CancellationToken ct)
    {
        var q=db.Set<Booking>().Where(b=>!b.IsDeleted);
        if(actor.Role=="User")return q.Where(b=>b.UserId==actor.Id);
        if(actor.Role=="Admin")return q;
        if(actor.Role!="Organization")throw new ResourceFailure(403,"FORBIDDEN","A server portal identity is required.");
        var m=await access.ContextAsync(actor.Id,ct)??throw new ResourceFailure(403,"FORBIDDEN","A single live organization assignment is required.");
        if(m.OrganizationStatus!="active"||m.ApprovalStatus!="approved"||!m.Permissions.BookingManagement||!await subscriptions.AllowsAsync(m.OrganizationId,"bookingManagement",ct))throw new ResourceFailure(403,"ENTITLEMENT_REQUIRED","Approved membership and booking entitlement are required.");
        q=q.Where(b=>b.OrganizationId==m.OrganizationId);if(!m.AllBranches)q=q.Where(b=>m.BranchIds.Contains(b.BranchId));return q;
    }
    private async Task<Booking> Owned(BookingActor actor,Guid id,CancellationToken ct)=>await(await Scope(actor,ct)).Include(b=>b.Proposal).SingleOrDefaultAsync(b=>b.Id==id,ct)??throw new ResourceFailure(404,"NOT_FOUND","Booking unavailable.");
    public async Task<CatalogPage<BookingData>> ListAsync(BookingActor actor,int page,int pageSize,CancellationToken ct)
    {var q=(await Scope(actor,ct)).AsNoTracking();var count=await q.CountAsync(ct);var rows=await q.OrderByDescending(b=>b.CreatedAt).ThenBy(b=>b.Id).Skip((page-1)*pageSize).Take(pageSize).Select(Projection).ToListAsync(ct);return new(await English(rows,ct),count,page,pageSize);}
    public async Task<BookingData> GetAsync(BookingActor actor,Guid id,CancellationToken ct)=>(await English([await(await Scope(actor,ct)).AsNoTracking().Where(b=>b.Id==id).Select(Projection).SingleOrDefaultAsync(ct)??throw new ResourceFailure(404,"NOT_FOUND","Booking unavailable.")],ct))[0];
    // Adds English branch/service names from the translation records; the stored snapshot names are kept.
    private async Task<IReadOnlyList<BookingData>> English(IReadOnlyList<BookingData> rows,CancellationToken ct)
    {
        if(rows.Count==0)return rows;
        var branchIds=rows.Select(r=>r.BranchId).Distinct().ToArray();var serviceIds=rows.Select(r=>r.ServiceId).Distinct().ToArray();
        var branches=await db.BranchTranslations.AsNoTracking().Where(t=>t.Language=="en"&&branchIds.Contains(t.BranchId)).Select(t=>new{t.BranchId,t.Name}).ToDictionaryAsync(t=>t.BranchId,t=>t.Name,ct);
        var services=await db.TicketServiceTranslations.AsNoTracking().Where(t=>t.Language=="en"&&serviceIds.Contains(t.TicketServiceId)).Select(t=>new{t.TicketServiceId,t.Name}).ToDictionaryAsync(t=>t.TicketServiceId,t=>t.Name,ct);
        var places=await LocalizedPlaces.EnglishAsync(db,"branch",ct);
        // Visitor display name for the organization/admin lists (profile name, else the account email) and whether the slot already started.
        var userIds=rows.Select(r=>r.UserId).Distinct().ToArray();
        var names=await db.UserProfiles.AsNoTracking().Where(p=>userIds.Contains(p.UserId)).Select(p=>new{p.UserId,p.Name}).ToDictionaryAsync(p=>p.UserId,p=>p.Name,ct);
        var emails=await db.Users.AsNoTracking().Where(u=>userIds.Contains(u.Id)).Select(u=>new{u.Id,u.Email}).ToDictionaryAsync(u=>u.Id,u=>u.Email,ct);
        var now=Now;bool Passed(BookingData r){try{return Appointment(r.Date,r.Time)<=now;}catch(ResourceFailure){return false;}}
        return rows.Select(r=>r with{BranchNameEn=branches.GetValueOrDefault(r.BranchId),ServiceNameEn=services.GetValueOrDefault(r.ServiceId),AddressEn=places.GetValueOrDefault(r.BranchId)?.Address,CityEn=places.GetValueOrDefault(r.BranchId)?.City,
            VisitorName=names.GetValueOrDefault(r.UserId) is {Length:>0} n?n:emails.GetValueOrDefault(r.UserId),StartPassed=Passed(r)}).ToList();
    }
    public async Task<IReadOnlyList<BookingHistory>> HistoryAsync(BookingActor actor,Guid id,CancellationToken ct)
    {if(!await(await Scope(actor,ct)).AsNoTracking().AnyAsync(b=>b.Id==id,ct))throw new ResourceFailure(404,"NOT_FOUND","Booking unavailable.");return await db.Set<BookingEvent>().AsNoTracking().Where(e=>e.BookingId==id).OrderBy(e=>e.At).ThenBy(e=>e.Id).Select(e=>new BookingHistory(e.Id,e.Event,e.From,e.To,e.Reason,e.At)).ToListAsync(ct);}
    public static DateTimeOffset Appointment(string date,string time)
    {
        if(!DateOnly.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)||!TimeOnly.TryParseExact(time,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out var hour)||time.Length!=5)throw Invalid("INVALID_DATE","Choose a valid date and time in Jordan time.");
        var wall=day.ToDateTime(hour,DateTimeKind.Unspecified);var zone=TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");if(zone.IsInvalidTime(wall)||zone.IsAmbiguousTime(wall))throw Invalid("INVALID_DATE","This local time is invalid or ambiguous.");return new(TimeZoneInfo.ConvertTimeToUtc(wall,zone));
    }
    public static void RequireFuture(DateTimeOffset start,DateTimeOffset now)
    {if(start<=now)throw Invalid("APPOINTMENT_PASSED","The appointment date or time has already passed in Jordan. Choose a future appointment.");}
    private static DateOnly JordanDay(DateTimeOffset instant)=>DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(instant,"Asia/Amman").DateTime);
    public static bool Allows(OperatingSchedule plan,DateOnly date,int start,int length)
    {
        if(plan.Closures.Any(d=>d.Date==date))return false;
        var special=plan.SpecialDays.SingleOrDefault(d=>d.Date==date);
        if(special is not null)return !special.IsClosed&&special.Periods.Any(p=>start>=p.OpenMinute&&start+length<=p.CloseMinute);
        var day=plan.Week.SingleOrDefault(d=>d.Day==(int)date.DayOfWeek);return day?.IsOpen==true&&day.Periods.Any(p=>start>=p.OpenMinute&&start+length<=p.CloseMinute);
    }
    // A branch that never configured assistance still serves one assisted visitor at a time; an explicit 0 disables it.
    internal const int DefaultAssistanceCapacity=1;
    internal static int AssistCapacity(int? configured)=>configured??DefaultAssistanceCapacity;
    private sealed record Occupied(Guid ServiceId,bool Assistant,DateTimeOffset Start,DateTimeOffset End);
    private static int Peak(IReadOnlyList<Occupied> rows,DateTimeOffset start)=>rows.Count==0?0:rows.Select(r=>r.Start<start?start:r.Start).Append(start).Max(t=>rows.Count(r=>r.Start<=t&&r.End>t));
    private async Task<(Branch Branch,TicketService Service,DateTimeOffset Start,DateTimeOffset End)> Slot(string owner,BookingCreate input,Guid? exclude,CancellationToken ct)
    {
        if(input.TimeZone!="Asia/Amman"||input.Purpose.Length>4000||input.GuidanceMethod?.Length>200)throw Invalid("VALIDATION_ERROR","Check the appointment fields and time zone.");
        var start=Appointment(input.Date,input.Time);var now=Now;RequireFuture(start,now);
        var branch=await CatalogReader.Published(db).SingleOrDefaultAsync(b=>b.Id==input.BranchId,ct)??throw new ResourceFailure(404,"INVALID_BRANCH","Choose a published branch.");
        if(!branch.BookingEnabled)throw new ResourceFailure(409,"EXTERNAL_BOOKING_REQUIRED","Online booking is disabled for this branch.");
        if(!await subscriptions.AllowsAsync(branch.OrganizationId,"bookingManagement",ct))throw new ResourceFailure(403,"ENTITLEMENT_REQUIRED","Online booking entitlement is unavailable.");
        var service=await db.Set<TicketService>().AsNoTracking().SingleOrDefaultAsync(s=>s.Id==input.ServiceId&&s.BranchId==branch.Id&&!s.IsRemoved&&s.Active&&s.Available&&s.IsPublished&&s.Status=="published",ct);
        if(service?.DurationMinutes is null||service.Capacity is null||service.BufferMinutes is null||service.ConfiguredById is null)throw Invalid("INVALID_SERVICE","Choose a server-configured published service; unverified historical configuration is not bookable.");
        // All visits must fit approved hours. Only assisted visits have an advance-booking window.
        if(input.RequiresAssistant&&(branch.MinAdvanceMinutes is int notice&&start-now<TimeSpan.FromMinutes(notice)||branch.MaxAdvanceDays is int horizon&&start-now>TimeSpan.FromDays(horizon)))throw Invalid("OUTSIDE_HOURS","Outside the configured booking window.");
        if(branch.OperatingScheduleId is null)throw new ResourceFailure(409,"HOURS_UNAVAILABLE","Approved operating hours are required.");
        var plans=await ServiceSchedules.Load(db,branch.Id,new[]{branch.OperatingScheduleId,service.OperatingScheduleId}.OfType<Guid>(),ct);var plan=plans[branch.OperatingScheduleId.Value];var own=service.OperatingScheduleId is Guid key?plans[key]:null;
        var time=TimeOnly.ParseExact(input.Time,"HH:mm",CultureInfo.InvariantCulture);if(!Allows(plan,DateOnly.ParseExact(input.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture),time.Hour*60+time.Minute,service.DurationMinutes.Value+service.BufferMinutes.Value)||!ServiceSchedules.Allows(own,DateOnly.ParseExact(input.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture),time.Hour*60+time.Minute,service.DurationMinutes.Value+service.BufferMinutes.Value))throw Invalid("OUTSIDE_HOURS","The entire appointment and buffer must fit within the approved periods.");
        var end=start.AddMinutes(service.DurationMinutes.Value+service.BufferMinutes.Value);
        var q=db.Set<Booking>().AsNoTracking().Where(b=>!b.IsDeleted&&b.Id!=exclude&&Active.Contains(b.Status)&&b.StartsAt<end&&b.EndsAt>start&&(b.Status!="pending"||b.HoldExpiresAt==null||b.HoldExpiresAt>now));
        if(await q.AnyAsync(b=>b.UserId==owner,ct))throw new ResourceFailure(409,"BOOKING_OVERLAP","You already have an overlapping booking.");
        var occupied=await q.Where(b=>b.BranchId==branch.Id&&b.Status!="waitlisted").Select(b=>new Occupied(b.ServiceId,b.RequiresAssistant,b.StartsAt,b.EndsAt)).ToListAsync(ct);
        if(Peak(occupied.Where(b=>b.ServiceId==service.Id).ToArray(),start)>=service.Capacity||branch.Capacity is int capacity&&Peak(occupied,start)>=capacity)throw new ResourceFailure(409,"SERVICE_CAPACITY","The full appointment interval has no remaining capacity.");
        if(input.RequiresAssistant&&(AssistCapacity(branch.AssistanceCapacity)<1||Peak(occupied.Where(b=>b.Assistant).ToArray(),start)>=AssistCapacity(branch.AssistanceCapacity)))throw new ResourceFailure(409,"ASSISTANCE_CAPACITY","Assistance capacity is unavailable for the full interval.");
        RequireFuture(start,Now);
        return(branch,service,start,end);
    }
    private void CommitEvent(BookingActor actor,Booking b,string action,string? from,string reason)
    {
        var now=Now;b.Revision++;b.Version=Guid.NewGuid();b.UpdatedAt=now;
        db.Add(new BookingEvent{Id=Guid.NewGuid(),BookingId=b.Id,ActorId=actor.Id,ActorRole=actor.Role,Event=action,From=from,To=b.JourneyState,Reason=reason,At=now});
        db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor.Id,Action=action,ResourceType="booking",ResourceId=b.Id.ToString(),Reason=reason,OccurredAt=now});
        var message=string.Join(" · ",new[]{b.Date.ToString("yyyy-MM-dd"),b.Time,reason}.Where(s=>s.Length>0));
        db.Add(new UserNotification{Id=Guid.NewGuid(),OwnerId=b.UserId,Title=action,Message=message,BookingReference=b.Id.ToString(),CreatedAt=now,Version=Guid.NewGuid()});
        db.Add(new OrganizationNotification{Id=Guid.NewGuid(),OrganizationId=b.OrganizationId,BranchId=b.BranchId,CreatedById=actor.Id,Type="visit",Title=action,Message=message,CreatedAt=now,Version=Guid.NewGuid()});
    }
    public async Task<BookingData> CreateAsync(BookingActor actor,Guid command,BookingCreate input,CancellationToken ct)
    {
        if(actor.Role!="User")throw new ResourceFailure(403,"FORBIDDEN","Self booking requires the User portal.");if(command==Guid.Empty)throw Invalid("IDEMPOTENCY_REQUIRED","A unique retry identifier is required.");
        var hash=SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input));await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var prior=await db.Set<Booking>().AsNoTracking().Include(b=>b.Proposal).SingleOrDefaultAsync(b=>b.UserId==actor.Id&&b.CommandId==command,ct);
        if(prior is not null){if(!CryptographicOperations.FixedTimeEquals(hash,prior.RequestHash))throw new ResourceFailure(409,"IDEMPOTENCY_CONFLICT","This retry identifier belongs to a different request.");await tx.CommitAsync(ct);return Dto(prior);}
        var slot=await Slot(actor.Id,input,null,ct);var id=Guid.NewGuid();var secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();var now=Now;RequireFuture(slot.Start,now);
        var b=new Booking{Id=id,UserId=actor.Id,BranchId=slot.Branch.Id,OrganizationId=slot.Branch.OrganizationId,ServiceId=slot.Service.Id,CommandId=command,RequestHash=hash,Reference="WUS-"+id.ToString("N").ToUpperInvariant(),Date=DateOnly.ParseExact(input.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture),Time=input.Time,StartsAt=slot.Start,EndsAt=slot.End,DurationMinutes=slot.Service.DurationMinutes!.Value,BufferMinutes=slot.Service.BufferMinutes!.Value,RequiresAssistant=input.RequiresAssistant,Purpose=input.Purpose,GuidanceMethod=input.GuidanceMethod,BranchName=slot.Branch.Name,ServiceName=slot.Service.Name,Address=slot.Branch.Address,City=slot.Branch.City,Latitude=slot.Branch.Latitude,Longitude=slot.Branch.Longitude,Status=input.RequiresAssistant?"pending":"confirmed",JourneyState="not-started",CreatedAt=now,HoldExpiresAt=input.RequiresAssistant&&slot.Branch.PendingHoldMinutes is int hold?now.AddMinutes(hold):null,PassHash=SHA256.HashData(Encoding.UTF8.GetBytes(secret)),ProtectedPass=passes.Protect(secret)};
        db.Add(b);CommitEvent(actor,b,"booking-created",null,"");RequireFuture(slot.Start,Now);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Dto(b);
    }
    private void Preconditions(Booking b,Guid expected,long revision)
    {if(b.Version!=expected||b.Revision!=revision)throw new ResourceFailure(412,"STALE_BOOKING","The booking changed; reload before retrying.");if(b.Status=="pending"&&b.HoldExpiresAt<=Now)throw new ResourceFailure(409,"HOLD_EXPIRED","The pending hold expired. No approval or journey action was applied.");}
    public async Task<BookingData> ChangeAsync(BookingActor actor,Guid id,Guid expected,JourneyCommand input,CancellationToken ct)
    {
        if(input.TimeZone!="Asia/Amman"||input.Reason.Length>1000)throw Invalid("VALIDATION_ERROR","Check the action reason and time zone.");
        await using var tx=db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;var b=await Owned(actor,id,ct);Preconditions(b,expected,input.ExpectedRevision);var from=b.JourneyState;var now=Now;var staff=actor.Role is "Admin" or "Organization";
        if(!Active.Contains(b.Status))throw Closed();if(b.ScheduleBlocked&&input.Action is "approve" or "depart" or "arrive" or "receive")throw new ResourceFailure(409,"BRANCH_CLOSED","This appointment is affected by an operating-hours change.");
        if(input.Action is "receive" or "finish"&&actor.Role=="Organization"&&(!await access.AllowsAsync(actor.Id,b.OrganizationId,b.BranchId,"queueManagement",ct)||!await subscriptions.AllowsAsync(b.OrganizationId,"queueManagement",ct)))throw new ResourceFailure(403,"ENTITLEMENT_REQUIRED","Reception permission and entitlement are required.");
        switch(input.Action){
            case "approve":
                if(!staff||b.Status!="pending"||b.Proposal is not null)throw Closed();if(Appointment(b.Date.ToString("yyyy-MM-dd"),b.Time)<=Now)throw Invalid("APPOINTMENT_PASSED","This appointment time has already passed. Reschedule it or cancel it.");var approved=await Slot(b.UserId,new(b.BranchId,b.ServiceId,b.Date.ToString("yyyy-MM-dd"),b.Time,b.RequiresAssistant,b.Purpose,b.GuidanceMethod,"Asia/Amman"),b.Id,ct);b.DurationMinutes=approved.Service.DurationMinutes!.Value;b.BufferMinutes=approved.Service.BufferMinutes!.Value;b.EndsAt=approved.End;b.ServiceName=approved.Service.Name;b.Status="confirmed";b.JourneyState="not-started";break;
            case "depart":
                if(actor.Role!="User"||b.Status!="confirmed"||b.Proposal is not null||from!="not-started"||JordanDay(now)!=b.Date||now<b.StartsAt.AddHours(-2)||now>b.StartsAt.AddMinutes(30))throw Closed();b.JourneyState="on-the-way";b.DepartedAt=now;break;
            case "arrive":
                if(actor.Role!="User"||b.Status!="confirmed"||from!="on-the-way"||JordanDay(now)!=b.Date||now>b.StartsAt.AddMinutes(30))throw Closed();b.JourneyState="arrived";b.ArrivedAt=now;break;
            case "receive":
                if(!staff||b.Status!="confirmed"||from!="arrived")throw Closed();if(b.VerifiedById!=actor.Id||b.VerifiedAt is null||now-b.VerifiedAt>TimeSpan.FromMinutes(10)||b.PassUsedAt is not null)throw new ResourceFailure(409,"QR_REQUIRED","Verify the visitor pass with the current reception account before receiving the visitor.");b.PassUsedAt=now;b.Status="in-progress";b.JourneyState="serving";b.ReceivedAt=now;break;
            case "finish":
                if(!staff||b.Status!="in-progress"||from!="serving")throw Closed();b.Status="completed";b.JourneyState="completed";b.CompletedAt=now;break;
            case "no-show":
                if(!staff||b.Status is not("confirmed" or "in-progress")||from is "arrived" or "serving" or "completed"||now<b.StartsAt.AddMinutes(30)||string.IsNullOrWhiteSpace(input.Reason))throw Closed();b.Status="no-show";b.JourneyState="no-show";break;
            case "cancel":
                if(string.IsNullOrWhiteSpace(input.Reason)||actor.Role=="User"&&b.Status is not("pending" or "confirmed" or "waitlisted"))throw Closed();b.Status="cancelled";b.JourneyState="cancelled";b.CancelledAt=now;b.CancellationReason=input.Reason.Trim();b.VerifiedAt=null;b.VerifiedById=null;if(b.Proposal is not null){db.Remove(b.Proposal);b.Proposal=null;}break;
            default:throw Invalid("INVALID_ACTION","This action is unavailable. No alternate workflow was attempted.");
        }
        CommitEvent(actor,b,input.Action,from,input.Reason.Trim());await db.SaveChangesAsync(ct);if(tx!=null)await tx.CommitAsync(ct);return Dto(b);
    }
    private void Rotate(Booking b)
    {
        var secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();b.PassHash=SHA256.HashData(Encoding.UTF8.GetBytes(secret));b.ProtectedPass=passes.Protect(secret);b.VerifiedAt=null;b.VerifiedById=null;b.PassUsedAt=null;b.DepartedAt=null;b.ArrivedAt=null;b.ReceivedAt=null;b.CompletedAt=null;b.ScheduleBlocked=false;b.ScheduleConflict=false;b.ScheduleConflictAt=null;b.JourneyState="not-started";
    }
    private void ApplySlot(Booking b,(Branch Branch,TicketService Service,DateTimeOffset Start,DateTimeOffset End) slot,string date,string time,bool assistance)
    {b.BranchId=slot.Branch.Id;b.OrganizationId=slot.Branch.OrganizationId;b.ServiceId=slot.Service.Id;b.Date=DateOnly.ParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture);b.Time=time;b.StartsAt=slot.Start;b.EndsAt=slot.End;b.DurationMinutes=slot.Service.DurationMinutes!.Value;b.BufferMinutes=slot.Service.BufferMinutes!.Value;b.BranchName=slot.Branch.Name;b.ServiceName=slot.Service.Name;b.Address=slot.Branch.Address;b.City=slot.Branch.City;b.Latitude=slot.Branch.Latitude;b.Longitude=slot.Branch.Longitude;b.RequiresAssistant=assistance;}
    public async Task<BookingData> RescheduleAsync(BookingActor actor,Guid id,Guid expected,AppointmentEdit input,CancellationToken ct)
    {
        if(input.Reason.Length>1000||input.TimeZone!="Asia/Amman")throw Invalid("VALIDATION_ERROR","Check the rescheduling reason and time zone.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var b=await Owned(actor,id,ct);Preconditions(b,expected,input.ExpectedRevision);
        // The visitor may move a pending booking, or a confirmed unassisted one that has not started yet.
        var ownMove=b.Status=="pending"||b.Status=="confirmed"&&!b.RequiresAssistant&&b.JourneyState=="not-started"&&b.Proposal is null;
        if(actor.Role=="User"&&!ownMove||b.Status is not("pending" or "confirmed"))throw Closed();
        if(actor.Role!="Admin"&&input.BranchId!=b.BranchId)throw new ResourceFailure(403,"FORBIDDEN","Changing the branch requires the Admin portal.");
        if(actor.Role!="User"&&string.IsNullOrWhiteSpace(input.Reason))throw Invalid("REASON_REQUIRED","Explain the proposed appointment change.");
        if(actor.Role=="Organization"&&input.RequiresAssistant!=b.RequiresAssistant)throw new ResourceFailure(403,"FORBIDDEN","Visitor assistance requirements cannot be changed by organization staff.");
        var slot=await Slot(b.UserId,new(input.BranchId,input.ServiceId,input.Date,input.Time,input.RequiresAssistant,b.Purpose,b.GuidanceMethod,input.TimeZone),b.Id,ct);var now=Now;RequireFuture(slot.Start,now);var from=b.JourneyState;
        if(actor.Role!="User"&&b.Status=="confirmed"){
            var p=b.Proposal;if(p is null){p=new(){BookingId=b.Id};b.Proposal=p;db.Add(p);}p.BranchId=slot.Branch.Id;p.OrganizationId=slot.Branch.OrganizationId;p.ServiceId=slot.Service.Id;p.Date=DateOnly.ParseExact(input.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture);p.Time=input.Time;p.RequiresAssistant=input.RequiresAssistant;p.Reason=input.Reason.Trim();p.CreatedAt=now;p.ExpiresAt=slot.Start<now.AddDays(1)?slot.Start:now.AddDays(1);CommitEvent(actor,b,"appointment-proposed",from,input.Reason.Trim());
        }else{
            var direct=actor.Role=="User"&&!input.RequiresAssistant;ApplySlot(b,slot,input.Date,input.Time,input.RequiresAssistant);Rotate(b);b.Status=direct?"confirmed":"pending";b.HoldExpiresAt=!direct&&slot.Branch.PendingHoldMinutes is int hold?now.AddMinutes(hold):null;if(b.Proposal is not null){db.Remove(b.Proposal);b.Proposal=null;}CommitEvent(actor,b,"reschedule",from,input.Reason.Trim());
        }
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Dto(b);
    }
    public async Task<BookingData> RespondAsync(BookingActor actor,Guid id,Guid expected,long revision,bool accept,string reason,CancellationToken ct)
    {
        if(actor.Role!="User")throw new ResourceFailure(403,"FORBIDDEN","The visitor must respond to the appointment proposal.");if(reason.Length>1000||!accept&&string.IsNullOrWhiteSpace(reason))throw Invalid("REASON_REQUIRED","Provide a reason when declining the proposal.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var b=await Owned(actor,id,ct);Preconditions(b,expected,revision);var p=b.Proposal??throw new ResourceFailure(404,"NOT_FOUND","No appointment proposal is pending.");if(b.Status!="confirmed")throw Closed();var from=b.JourneyState;
        if(accept){if(p.ExpiresAt<=Now)throw new ResourceFailure(409,"PROPOSAL_EXPIRED","The appointment proposal expired.");var slot=await Slot(b.UserId,new(p.BranchId,p.ServiceId,p.Date.ToString("yyyy-MM-dd"),p.Time,p.RequiresAssistant,b.Purpose,b.GuidanceMethod,"Asia/Amman"),b.Id,ct);RequireFuture(slot.Start,Now);ApplySlot(b,slot,p.Date.ToString("yyyy-MM-dd"),p.Time,p.RequiresAssistant);Rotate(b);}
        var explanation=string.IsNullOrWhiteSpace(reason)?p.Reason:reason.Trim();db.Remove(p);b.Proposal=null;CommitEvent(actor,b,accept?"proposal-accepted":"proposal-declined",from,explanation);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Dto(b);
    }
    public async Task<VisitPass> PassAsync(BookingActor actor,Guid id,CancellationToken ct)
    {
        if(actor.Role!="User")throw new ResourceFailure(403,"FORBIDDEN","Only the visitor may display the pass.");
        var b=await(await Scope(actor,ct)).AsNoTracking().SingleOrDefaultAsync(b=>b.Id==id,ct)??throw new ResourceFailure(404,"NOT_FOUND","Booking unavailable.");
        if(b.Status!="confirmed"||b.ScheduleBlocked||b.PassUsedAt is not null)throw new ResourceFailure(409,"PASS_UNAVAILABLE","The pass is unavailable in the current appointment state.");
        string secret;try{secret=passes.Unprotect(b.ProtectedPass);}catch(CryptographicException){throw new ResourceFailure(503,"PASS_UNAVAILABLE","The protected pass could not be opened. No replacement was generated.");}return new("WUSOOL:1:"+b.Id+":"+secret,b.Reference,b.Date.ToString("yyyy-MM-dd"),b.Time);
    }
    public async Task<BookingData> VerifyAsync(BookingActor actor,Guid id,Guid expected,long revision,string payload,CancellationToken ct)
    {
        if(actor.Role is not("Admin" or "Organization"))throw new ResourceFailure(403,"FORBIDDEN","Reception access is required.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var b=await Owned(actor,id,ct);Preconditions(b,expected,revision);
        if(actor.Role=="Organization"&&(!await access.AllowsAsync(actor.Id,b.OrganizationId,b.BranchId,"queueManagement",ct)||!await subscriptions.AllowsAsync(b.OrganizationId,"queueManagement",ct)))throw new ResourceFailure(403,"ENTITLEMENT_REQUIRED","Reception permission is required.");
        var parts=payload.Split(':');if(parts.Length!=4||parts[0]!="WUSOOL"||parts[1]!="1"||!Guid.TryParse(parts[2],out var supplied)||supplied!=id||parts[3].Length!=48||parts[3].Any(c=>!"0123456789abcdef".Contains(c))||!CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(parts[3])),b.PassHash))throw Invalid("INVALID_QR","Invalid visitor pass.");
        if(b.PassUsedAt is not null)throw new ResourceFailure(409,"QR_USED","The visitor has already been received.");if(b.Status!="confirmed"||b.JourneyState!="arrived"||b.ScheduleBlocked||b.Date!=JordanDay(Now))throw new ResourceFailure(409,"QR_NOT_READY","The visitor must report arrival on the confirmed appointment day.");
        b.VerifiedById=actor.Id;b.VerifiedAt=Now;CommitEvent(actor,b,"qr-verified",b.JourneyState,"Visitor pass verified at reception");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Dto(b);
    }
}
