using Wusool.Application.Catalog;

namespace Wusool.Application.Bookings;

public sealed record BookingActor(string Id,string Role);
public sealed record BookingCreate(Guid BranchId,Guid ServiceId,string Date,string Time,bool RequiresAssistant,string Purpose,string? GuidanceMethod,string TimeZone);
public sealed record BookingData(Guid Id,string UserId,Guid OrganizationId,Guid BranchId,Guid ServiceId,string Reference,string Date,string Time,string TimeZone,int DurationMinutes,int BufferMinutes,bool RequiresAssistant,string Purpose,string? GuidanceMethod,string BranchName,string ServiceName,string? Address,string? City,decimal? Latitude,decimal? Longitude,string Status,string JourneyState,long Revision,Guid Version,DateTimeOffset CreatedAt,DateTimeOffset UpdatedAt,DateTimeOffset? HoldExpiresAt,bool ScheduleBlocked,AppointmentProposalData? AppointmentProposal=null,bool ScheduleConflict=false,DateTimeOffset? ScheduleConflictAt=null,string? BranchNameEn=null,string? ServiceNameEn=null,string? AddressEn=null,string? CityEn=null,string? VisitorName=null,bool StartPassed=false);
public sealed record AppointmentProposalData(Guid BranchId,Guid ServiceId,string Date,string Time,bool RequiresAssistant,string Reason,DateTimeOffset CreatedAt,DateTimeOffset ExpiresAt);
public sealed record AppointmentEdit(Guid BranchId,Guid ServiceId,string Date,string Time,bool RequiresAssistant,string Reason,long ExpectedRevision,string TimeZone);
public sealed record JourneyCommand(string Action,string Reason,long ExpectedRevision,string TimeZone);
public sealed record BookingHistory(Guid Id,string Event,string? From,string To,string Reason,DateTimeOffset At);
public sealed record VisitPass(string Payload,string Reference,string Date,string Time);
public interface IBookings
{
    Task<object> AvailabilityAsync(string owner,Guid branch,Guid service,string date,bool assistant,CancellationToken ct,Guid? excludeBookingId=null);
    Task<BookingData> GuidanceAsync(BookingActor actor,Guid id,Guid expected,string method,CancellationToken ct);
    Task<object> TrackingAsync(BookingActor actor,Guid id,CancellationToken ct);
    Task<BookingData> CreateAsync(BookingActor actor,Guid command,BookingCreate input,CancellationToken ct);
    Task<CatalogPage<BookingData>> ListAsync(BookingActor actor,int page,int pageSize,CancellationToken ct);
    Task<BookingData> GetAsync(BookingActor actor,Guid id,CancellationToken ct);
    Task<IReadOnlyList<BookingHistory>> HistoryAsync(BookingActor actor,Guid id,CancellationToken ct);
    Task<BookingData> ChangeAsync(BookingActor actor,Guid id,Guid expected,JourneyCommand input,CancellationToken ct);
    Task<VisitPass> PassAsync(BookingActor actor,Guid id,CancellationToken ct);
    Task<BookingData> VerifyAsync(BookingActor actor,Guid id,Guid expected,long revision,string payload,CancellationToken ct);
    Task<BookingData> RescheduleAsync(BookingActor actor,Guid id,Guid expected,AppointmentEdit input,CancellationToken ct);
    Task<BookingData> RespondAsync(BookingActor actor,Guid id,Guid expected,long revision,bool accept,string reason,CancellationToken ct);
}
public interface IBookingHoursImpact
{
    // Participates in the caller's hours-approval transaction; never commits alone.
    Task<IReadOnlyList<Guid>> ReconcileAsync(BookingActor actor,Guid branch,Guid schedule,CancellationToken ct);
}

