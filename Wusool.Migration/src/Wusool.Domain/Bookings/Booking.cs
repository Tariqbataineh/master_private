namespace Wusool.Domain.Bookings;

public sealed class Booking
{
    public Guid Id { get; set; }
    public string UserId { get; set; }="";
    public Guid OrganizationId { get; set; }
    public Guid BranchId { get; set; }
    public Guid ServiceId { get; set; }
    public Guid CommandId { get; set; }
    public byte[] RequestHash { get; set; }=[];
    public string Reference { get; set; }="";
    public DateOnly Date { get; set; }
    public string Time { get; set; }="";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public int DurationMinutes { get; set; }
    public int BufferMinutes { get; set; }
    public bool RequiresAssistant { get; set; }
    public string Purpose { get; set; }="";
    public string? GuidanceMethod { get; set; }
    public string BranchName { get; set; }="";
    public string ServiceName { get; set; }="";
    public string? Address { get; set; }
    public string? City { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string Status { get; set; }="";
    public string JourneyState { get; set; }="";
    public long Revision { get; set; }
    public Guid Version { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? HoldExpiresAt { get; set; }
    public DateTimeOffset? DepartedAt { get; set; }
    public DateTimeOffset? ArrivedAt { get; set; }
    public DateTimeOffset? ReceivedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    public bool ScheduleBlocked { get; set; }
    public bool ScheduleConflict { get; set; }
    public DateTimeOffset? ScheduleConflictAt { get; set; }
    public bool IsDeleted { get; set; }
    // Never projected by ordinary booking reads. The pass is returned only to its owner.
    public byte[] PassHash { get; set; }=[];
    public string ProtectedPass { get; set; }="";
    public string? VerifiedById { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public DateTimeOffset? PassUsedAt { get; set; }
    public BookingProposal? Proposal { get; set; }
}
public sealed class BookingProposal
{
    public Guid BookingId { get; set; }
    public Guid BranchId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid ServiceId { get; set; }
    public DateOnly Date { get; set; }
    public string Time { get; set; }="";
    public bool RequiresAssistant { get; set; }
    public string Reason { get; set; }="";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
public sealed class BookingEvent
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public string ActorId { get; set; }="";
    public string ActorRole { get; set; }="";
    public string Event { get; set; }="";
    public string? From { get; set; }
    public string To { get; set; }="";
    public string Reason { get; set; }="";
    public DateTimeOffset At { get; set; }
}
