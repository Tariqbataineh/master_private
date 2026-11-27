namespace Wusool.Domain.Schema.Communication;

// Persistence only. No state defaults, seeded records, permission grants or provider success.

public sealed class SupportMessage : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public string ActorId { get; set; } = "";
    public string Body { get; set; } = "";
    public bool IsInternal { get; set; }
    public DateTimeOffset SentAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class SupportAttachment : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public Guid? MessageId { get; set; }
    public Guid MediaAssetId { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class SupportCaseEvent : ActivityEvent
{
    public Guid RequestId { get; set; }
    public string? FromState { get; set; }
    public string ToState { get; set; } = "";
    public string? Reason { get; set; }
}

public sealed class Announcement : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Audience { get; set; } = "";
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public bool Enabled { get; set; }
    public string? CreatedById { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AnnouncementRead : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AnnouncementId { get; set; }
    public string UserId { get; set; } = "";
    public DateTimeOffset ReadAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class DeliveryOutbox : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? RecipientUserId { get; set; }
    public string Channel { get; set; } = "";
    public string Destination { get; set; } = "";
    public Guid? TemplateId { get; set; }
    public byte[] ProtectedPayload { get; set; } = [];
    public string State { get; set; } = "";
    public int Attempts { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public string? ProviderReference { get; set; }
    public string? LastErrorCode { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AdminNotification : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string RecipientId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTimeOffset? ReadAt { get; set; }
    public string? ResourceType { get; set; }
    public string? ResourceReference { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
