namespace Wusool.Application.Billing;

public sealed record EntitlementData(int Branches,int OrganizationUsers,int AiAnalysesPerMonth,bool ServiceManagement,bool BookingManagement,bool QueueManagement,bool AccessibilityEvidence,bool Reporting,bool AuditHistory);
public sealed record SubscriptionData(Guid Id,Guid OrganizationId,string Origin,string Status,DateTimeOffset StartDate,DateTimeOffset? EndDate,bool NonExpiring,Guid Version,EntitlementData Entitlements);
public sealed record EnterpriseGrant(Guid OrganizationId,string Reason,DateTimeOffset StartDate,DateTimeOffset? EndDate,bool NonExpiring,EntitlementData Entitlements);
public interface ISubscriptions
{
    Task<Wusool.Application.Catalog.CatalogPage<SubscriptionData>> ListAsync(Wusool.Application.Catalog.ManagementActor actor,int page,int pageSize,CancellationToken ct);
    Task<SubscriptionData?> CurrentAsync(Guid organization,CancellationToken ct);
    Task<SubscriptionData?> GrantAsync(Guid organization,CancellationToken ct);
    Task<SubscriptionData> GrantAsync(string actor,EnterpriseGrant grant,bool create,Guid? expected,CancellationToken ct);
    Task<bool> AllowsAsync(Guid organization,string feature,CancellationToken ct);
}
