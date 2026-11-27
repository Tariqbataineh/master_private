namespace Wusool.Domain.Schema.Navigation;

// Persistence only. No state defaults, seeded records, permission grants or provider success.

public sealed class NavigationVersion : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public int Number { get; set; }
    public string State { get; set; } = "";
    public string? CreatedById { get; set; }
    public string? PublishedById { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class NavigationNode : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NavigationVersionId { get; set; }
    public Guid? FloorId { get; set; }
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public decimal? X { get; set; }
    public decimal? Y { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? Kind { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class NavigationEdge : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NavigationVersionId { get; set; }
    public Guid FromNodeId { get; set; }
    public Guid ToNodeId { get; set; }
    public string? Instruction { get; set; }
    public decimal? Distance { get; set; }
    public bool? Accessible { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class NavigationJourney : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public Guid BranchId { get; set; }
    public Guid? NavigationVersionId { get; set; }
    public Guid? BookingId { get; set; }
    public string State { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class NavigationJourneyStep : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JourneyId { get; set; }
    public Guid? NodeId { get; set; }
    public int Position { get; set; }
    public string State { get; set; } = "";
    public DateTimeOffset? OccurredAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
