namespace Wusool.Domain.Schema.Reviews;

// Persistence only. No state defaults, seeded records, permission grants or provider success.

public sealed class VisitReview : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public Guid BranchId { get; set; }
    public Guid BookingId { get; set; }
    public int Rating { get; set; }
    public string? Title { get; set; }
    public string Comment { get; set; } = "";
    public string? InformationAccuracy { get; set; }
    public string? Recommended { get; set; }
    public Guid? PhotoMediaId { get; set; }
    public string State { get; set; } = "";
    public bool ModerationLocked { get; set; }
    public string? ReviewedById { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public bool IsDeleted { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ReviewModerationEvent : ActivityEvent
{
    public Guid ReviewId { get; set; }
    public string Action { get; set; } = "";
    public string? Reason { get; set; }
}

public sealed class AccessibilityReport : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public Guid? BranchId { get; set; }
    public Guid? BookingId { get; set; }
    public string Subject { get; set; } = "";
    public string Description { get; set; } = "";
    public string? IssueType { get; set; }
    public string? Severity { get; set; }
    public DateOnly? ObservedDate { get; set; }
    public string State { get; set; } = "";
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? ReviewedById { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AccessibilityReportMedia : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportId { get; set; }
    public Guid MediaAssetId { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class PlaceSubmission : IVersionedSchemaRecord
{
    public string? PlaceType { get; set; }
    public string? AccessibilityNotes { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public string? City { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? Description { get; set; }
    public string State { get; set; } = "";
    public Guid? BranchId { get; set; }
    public string? ReviewedById { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ReviewAccessibilityFeature : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReviewId { get; set; }
    public string FeatureKey { get; set; } = "";
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
