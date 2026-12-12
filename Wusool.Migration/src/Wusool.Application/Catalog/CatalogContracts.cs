namespace Wusool.Application.Catalog;

public sealed record CatalogPage<T>(IReadOnlyList<T> Items,int Total,int Page,int PageSize);
public sealed record PublicOrganization(Guid Id,string Name,string? Type,string? Description,string? City,string? Address,string? Phone);
public sealed record PublicService(Guid Id,string Name,string? Description,string? Category);
public sealed record PublicPlace(Guid Id,Guid OrganizationId,string Name,string BranchName,string OrganizationName,string? City,string? Address,decimal? Latitude,decimal? Longitude,string? Category,IReadOnlyList<PublicService> Services);
public sealed record NotificationData(Guid Id,string OwnerId,string Title,string Message,string? BookingId,DateTimeOffset CreatedAt,string Status,Guid Version);
public sealed record SavedPlaces(IReadOnlyList<Guid> Items);
public sealed record MembershipContext(Guid MembershipId,Guid OrganizationId,string OrganizationStatus,string ApprovalStatus,string MembershipRole,bool AllBranches,IReadOnlyList<Guid> BranchIds,MembershipPermissions Permissions);
public sealed record MembershipPermissions(bool ServiceManagement,bool BookingManagement,bool QueueManagement,bool AccessibilityEvidence,bool Reporting,bool AuditHistory);
public sealed class ResourceFailure(int status,string code,string message):Exception(message)
{
    public int Status { get; }=status;
    public string Code { get; }=code;
}
public interface ICatalogReader
{
    Task<CatalogPage<PublicPlace>> PlacesAsync(string? search,int page,int pageSize,CancellationToken ct);
    Task<PublicPlace?> PlaceAsync(Guid id,CancellationToken ct);
    Task<CatalogPage<PublicOrganization>> OrganizationsAsync(int page,int pageSize,CancellationToken ct);
}
public interface IUserResources
{
    Task<SavedPlaces> SavedAsync(string owner,CancellationToken ct);
    Task<SavedPlaces> SetSavedAsync(string owner,Guid branch,bool saved,CancellationToken ct);
    Task<CatalogPage<NotificationData>> NotificationsAsync(string owner,int page,int pageSize,CancellationToken ct);
    Task<NotificationData> ReadNotificationAsync(string owner,Guid id,Guid expected,CancellationToken ct);
}
public interface IOrganizationAccess
{
    Task<MembershipContext?> ContextAsync(string owner,CancellationToken ct);
    Task<bool> AllowsAsync(string owner,Guid organization,Guid branch,string permission,CancellationToken ct);
}
