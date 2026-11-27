namespace Wusool.BalancedPreparation;

public sealed class SavedItem
{
 public Guid Id { get; set; }
 public string UserId { get; set; } = "";
 public string Kind { get; set; } = "";
 public Guid? OrganizationId { get; set; }
 public Guid? CatalogServiceId { get; set; }
 public Guid? TicketServiceId { get; set; }
 public Guid? BranchId { get; set; }
 public Guid? LegacyId { get; set; }
 public Guid? LegacyVersion { get; set; }
 public Guid Version { get; set; }
 public DateTimeOffset? CreatedAt { get; set; }
 public DateTimeOffset? UpdatedAt { get; set; }
 public Guid TargetId { get; set; }
 public bool MigratedFromLegacy { get; set; }
}
public sealed class PersonalNotification
{
 public string SourceKind { get; set; } = "";
 public Guid Id { get; set; }
 public string RecipientUserId { get; set; } = "";
 public string Title { get; set; } = "";
 public string Message { get; set; } = "";
 public DateTimeOffset? ReadAt { get; set; }
 public string? ResourceType { get; set; }
 public string? ResourceReference { get; set; }
 public Guid Version { get; set; }
 public DateTimeOffset CreatedAt { get; set; }
 public DateTimeOffset? UpdatedAt { get; set; }
 public string? BookingReference { get; set; }
}
