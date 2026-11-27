namespace Wusool.Application.Catalog;
public sealed record OrganizationOnboardingStatus(Guid Id,string Name,string State,DateTimeOffset RequestedAt,Guid? OrganizationId,string? RejectionReason=null);
public interface IOrganizationOnboarding
{
 Task<OrganizationOnboardingStatus?> StatusAsync(string owner,CancellationToken ct);
}
