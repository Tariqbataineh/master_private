namespace Wusool.Domain.Schema.Catalog;

// Persistence only. No state defaults, seeded records, permission grants or provider success.

public sealed class MediaAsset : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? CatalogOrganizationId { get; set; }
    public Guid? CatalogBranchId { get; set; }
    public Guid? CatalogTicketServiceId { get; set; }
    public Guid? CatalogServiceId { get; set; }
    public int? CatalogDeclaredPosition { get; set; }
    public string? StorageKey { get; set; }
    public string? OriginalName { get; set; }
    public string? ContentType { get; set; }
    public long? Length { get; set; }
    public byte[]? ContentHash { get; set; }
    public string? UploadedById { get; set; }
    public string? SourceUrl { get; set; }
    public string? ScanState { get; set; }
    public string? AvailabilityState { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class OrganizationTranslation : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public string Language { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class BranchTranslation : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public string Language { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ServiceCategory : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ParentId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ServiceTranslation : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ServiceId { get; set; }
    public string Language { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? Instructions { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class TicketServiceTranslation : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketServiceId { get; set; }
    public string Language { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? Instructions { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class BranchMedia : IVersionedSchemaRecord
{
    // Typed, validated organization authoring metadata; never AI-verified evidence.
    public string? AuthoringMetadataJson { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid MediaAssetId { get; set; }
    public int Position { get; set; }
    public string Kind { get; set; } = "";
    public string? Caption { get; set; }
    public string? Language { get; set; }
    public bool IsPublished { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AccessibilityFeature : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class BranchFacility : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid FeatureId { get; set; }
    public bool? Available { get; set; }
    public string? Notes { get; set; }
    public Guid? EvidenceMediaId { get; set; }
    public string? VerifiedById { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class BranchAccessibilityAssessment : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public string Source { get; set; } = "";
    public decimal? Score { get; set; }
    public string? Notes { get; set; }
    public string? ProviderReference { get; set; }
    public bool IsDemo { get; set; }
    public string? VerifiedById { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class BranchFloor : IVersionedSchemaRecord
{
    public string? DeclaredAccessibilityJson { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public int Position { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class BranchReviewDecision : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public string? ActorId { get; set; }
    public string State { get; set; } = "";
    public string? Reason { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class TicketServiceWeeklyHour : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketServiceId { get; set; }
    public int Day { get; set; }
    public int Position { get; set; }
    public bool IsOpen { get; set; }
    public int? OpenMinute { get; set; }
    public int? CloseMinute { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class TicketServiceClosedDate : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketServiceId { get; set; }
    public DateOnly Date { get; set; }
    public string? Reason { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class TicketServiceSpecialHour : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketServiceId { get; set; }
    public DateOnly Date { get; set; }
    public int Position { get; set; }
    public bool IsClosed { get; set; }
    public int? OpenMinute { get; set; }
    public int? CloseMinute { get; set; }
    public string? Note { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class OrganizationLegalProfile : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? RepresentativeName { get; set; }
    public string? RepresentativeJobTitle { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? CountryCode { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
