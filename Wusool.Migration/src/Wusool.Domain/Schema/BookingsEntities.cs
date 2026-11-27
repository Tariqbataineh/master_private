namespace Wusool.Domain.Schema.Bookings;

// Persistence only. No state defaults, seeded records, permission grants or provider success.

public sealed class QueueEntry : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid TicketServiceId { get; set; }
    public Guid? BookingId { get; set; }
    public string UserId { get; set; } = "";
    public int Number { get; set; }
    public string State { get; set; } = "";
    public DateTimeOffset JoinedAt { get; set; }
    public DateTimeOffset? CalledAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class BookingSupportNeed : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookingId { get; set; }
    public string Kind { get; set; } = "";
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
