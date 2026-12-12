namespace Wusool.Domain.Catalog;

// Separate business identifiers; membership always links back to an Identity account.
public sealed class Organization
{
    public Guid Id { get; set; }
    public string? CreatedByUserId { get; set; }
    public Guid? CreationKey { get; set; }
    public byte[]? CreationHash { get; set; }
    public string Name { get; set; } = "";
    public string? Type { get; set; }
    public string? PublicDescription { get; set; }
    public string? City { get; set; }
    public string? Address { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Website { get; set; }
    public string? Notes { get; set; }
    public string? Governorate { get; set; }
    public string? GooglePlaceId { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? RepresentativeUserId { get; set; }
    public string Status { get; set; } = "";
    public string ApprovalStatus { get; set; } = "";
    public bool IsDeleted { get; set; }
    public Guid Version { get; set; }
    public ICollection<Branch> Branches { get; set; } = [];
}

public sealed class Branch
{
    public Guid Id { get; set; }
    public string? CreatedByUserId { get; set; }
    public Guid? CreationKey { get; set; }
    public byte[]? CreationHash { get; set; }
    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;
    public string Name { get; set; } = "";
    public string? Code { get; set; }
    public string? Type { get; set; }
    public string? District { get; set; }
    public string? Governorate { get; set; }
    public string? GooglePlaceId { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset? CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public bool DetailsComplete { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public long HoursRevision { get; set; }
    public Guid? OperatingScheduleId { get; set; }
    public bool BookingEnabled { get; set; }
    public int? Capacity { get; set; }
    public int? AssistanceCapacity { get; set; }
    public int? MinAdvanceMinutes { get; set; }
    public int? MaxAdvanceDays { get; set; }
    public int? PendingHoldMinutes { get; set; }
    public ICollection<BranchDeclaredService> DeclaredServices { get; set; } = [];
    public string? City { get; set; }
    public string? Address { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string Status { get; set; } = "";
    public bool Active { get; set; }
    public bool IsPublished { get; set; }
    public bool IsDeleted { get; set; }
    public Guid Version { get; set; }
    public ICollection<BranchService> Services { get; set; } = [];
}

public sealed class BranchDeclaredService
{
    public Guid BranchId { get; set; }
    public int Position { get; set; }
    public string Name { get; set; } = "";
    public bool IsArchived { get; set; }
}

public sealed class CatalogService
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? Category { get; set; }
    public Guid? CategoryId { get; set; }
    public bool Active { get; set; }
    public Guid Version { get; set; }
}

public sealed class BranchService
{
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public Guid ServiceId { get; set; }
    public CatalogService Service { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public bool Active { get; set; }
}

public sealed class OrganizationMembership
{
    // Personal feed choices; null preserves the existing feed. Never authorization.
    public bool? NotifyBranchReviews { get; set; }
    public bool? NotifyBookings { get; set; }
    public bool? NotifyReports { get; set; }
    public bool? NotifyPayments { get; set; }
    public bool? NotifyEmail { get; set; }
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;
    public string UserId { get; set; } = "";
    public string MembershipRole { get; set; } = "";
    public bool Active { get; set; }
    public bool AllBranches { get; set; }
    public bool ServiceManagement { get; set; }
    public bool BookingManagement { get; set; }
    public bool QueueManagement { get; set; }
    public bool AccessibilityEvidence { get; set; }
    public bool Reporting { get; set; }
    public bool AuditHistory { get; set; }
    public Guid Version { get; set; }
    public ICollection<MembershipBranch> Branches { get; set; } = [];
}

public sealed class MembershipBranch
{
    public Guid MembershipId { get; set; }
    public OrganizationMembership Membership { get; set; } = null!;
    public Guid BranchId { get; set; }
    public Guid OrganizationId { get; set; }
    public Branch Branch { get; set; } = null!;
}

public sealed class UserSavedPlace : Wusool.Domain.Schema.Personalization.SavedItemRecord
{
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
}
