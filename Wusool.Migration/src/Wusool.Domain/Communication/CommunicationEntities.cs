namespace Wusool.Domain.Communication;

public sealed class UserNotification
{
    public Guid Id { get; set; }
    public string OwnerId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? BookingReference { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public Guid Version { get; set; }
}

// Written transactionally by individual business commands, never a public append API.
public sealed class AuditEvent
{
    public Guid Id { get; set; }
    public string ActorId { get; set; } = "";
    public string Action { get; set; } = "";
    public string ResourceType { get; set; } = "";
    public string ResourceId { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public string? Reason { get; set; }
}
