namespace Wusool.Domain.Schema.Security;

// Persistence only. No state defaults, seeded records, permission grants or provider success.

public sealed class AccountSecurityState : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public string? Status { get; set; }
    public string? StatusReason { get; set; }
    public DateTimeOffset? DisabledAt { get; set; }
    public DateTimeOffset? InitialPasswordChangedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AccountSession : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public byte[] HandleHash { get; set; } = [];
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? LastSeenAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public string? DeviceLabel { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class PermissionDefinition : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string? Description { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class RolePermission : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string RoleId { get; set; } = "";
    public Guid PermissionId { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class SecurityEvent : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? UserId { get; set; }
    public string? ActorId { get; set; }
    public string Event { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public string? CorrelationId { get; set; }
    public string? Detail { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class PrivilegedAccessRequest : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string RequestedById { get; set; } = "";
    public string TargetUserId { get; set; } = "";
    public string Reason { get; set; } = "";
    public string State { get; set; } = "";
    public string? ReviewedById { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
