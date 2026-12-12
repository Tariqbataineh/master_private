namespace Wusool.Domain.Communication;

/// <summary>Row of the canonical PersonalNotifications table; the discriminator column is SourceKind.</summary>
public abstract class PersonalNotificationRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}

public sealed class UserNotification : PersonalNotificationRecord
{
    public string OwnerId { get; set; } = "";
    public string? BookingReference { get; set; }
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
