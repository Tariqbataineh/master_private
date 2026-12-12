namespace Wusool.Domain.Schema.Administration;

// Persistence only. No state defaults, seeded records, permission grants or provider success.

public sealed class PlatformSetting : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public string ValueType { get; set; } = "";
    public string? UpdatedById { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ConfigurationVersion : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ResourceType { get; set; } = "";
    public string ResourceKey { get; set; } = "";
    public int Number { get; set; }
    public string DefinitionJson { get; set; } = "";
    public string State { get; set; } = "";
    public string? AuthorId { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class RuntimeIncident : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string CorrelationId { get; set; } = "";
    public string Code { get; set; } = "";
    public string? Route { get; set; }
    public string? SanitizedDetail { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class MaintenanceWindow : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public string Message { get; set; } = "";
    public string Scope { get; set; } = "";
    public bool Enabled { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AiAnalysisJob : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? BranchId { get; set; }
    public string? UserId { get; set; }
    public Guid? ProviderConfigurationId { get; set; }
    public string State { get; set; } = "";
    public string? ProviderReference { get; set; }
    public string? ResultJson { get; set; }
    public string? ErrorCode { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
