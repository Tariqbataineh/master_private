namespace Wusool.Domain.Billing;

public sealed class Subscription
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid? PlanId { get; set; }
    public string Origin { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTimeOffset StartDate { get; set; }
    public DateTimeOffset? EndDate { get; set; }
    public bool NonExpiring { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid Version { get; set; }
    public SubscriptionEntitlements Entitlements { get; set; } = null!;
}
public sealed class SubscriptionEntitlements
{
    public Guid SubscriptionId { get; set; }
    public int Branches { get; set; }
    public int OrganizationUsers { get; set; }
    public int AiAnalysesPerMonth { get; set; }
    public bool ServiceManagement { get; set; }
    public bool BookingManagement { get; set; }
    public bool QueueManagement { get; set; }
    public bool AccessibilityEvidence { get; set; }
    public bool Reporting { get; set; }
    public bool AuditHistory { get; set; }
}
public sealed class SubscriptionGrantHistory
{
    public Guid Id { get; set; }
    public Guid SubscriptionId { get; set; }
    public string ActorId { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTimeOffset At { get; set; }
    public DateTimeOffset StartDate { get; set; }
    public DateTimeOffset? EndDate { get; set; }
    public bool NonExpiring { get; set; }
    public int Branches { get; set; }
    public int OrganizationUsers { get; set; }
    public int AiAnalysesPerMonth { get; set; }
    public bool ServiceManagement { get; set; }
    public bool BookingManagement { get; set; }
    public bool QueueManagement { get; set; }
    public bool AccessibilityEvidence { get; set; }
    public bool Reporting { get; set; }
    public bool AuditHistory { get; set; }
}
