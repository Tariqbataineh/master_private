namespace Wusool.Domain.Catalog;

public sealed class TicketService
{
    public Guid Id { get; set; }
    public Guid BranchId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid? OperatingScheduleId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string? Category { get; set; }
    public Guid? CategoryId { get; set; }
    public string Instructions { get; set; } = "";
    public int? DurationMinutes { get; set; }
    public int? Capacity { get; set; }
    public int? BufferMinutes { get; set; }
    public bool Active { get; set; }
    public bool Available { get; set; }
    public bool IsPublished { get; set; }
    public bool IsRemoved { get; set; }
    public string Status { get; set; } = "";
    public string? SourceUrl { get; set; }
    public string VerificationStatus { get; set; } = "";
    public DateTimeOffset? VerifiedAt { get; set; }
    public string? VerifiedById { get; set; }
    public decimal? Fee { get; set; }
    public string? Currency { get; set; }
    // Historical imports may have only an unverified actor reference. Never create an Identity owner.
    public string? ConfiguredById { get; set; }
    public DateTimeOffset ConfiguredAt { get; set; }
    public Guid Version { get; set; }
    public ICollection<TicketRequiredDocument> RequiredDocuments { get; set; } = [];
}
public sealed class TicketRequiredDocument
{
    public Guid TicketServiceId { get; set; }
    public int Position { get; set; }
    public string Name { get; set; } = "";
}
