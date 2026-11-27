namespace Wusool.Domain.Communication;

public sealed class SupportRequest
{
    public Guid Id { get; set; }
    public string RequesterId { get; set; } = "";
    public Guid? OrganizationId { get; set; }
    public Guid? BranchId { get; set; }
    public string Subject { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public string? Priority { get; set; }
    public string? AssignedToUserId { get; set; }
    public Guid Version { get; set; }
    public Guid CommandId { get; set; }
}
