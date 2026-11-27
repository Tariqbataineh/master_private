namespace Wusool.Application.Catalog;

public sealed record ManagementActor(string UserId,bool IsAdmin);
public sealed record OrganizationEdit(string Name,string? Type,string? Email,string? Phone,string? City,string? Address,string? Website,string? Notes,string? PublicDescription,string? Governorate,string? GooglePlaceId,decimal? Latitude,decimal? Longitude);
public sealed record OrganizationData(Guid Id,OrganizationEdit Fields,string Status,string ApprovalStatus,string? RepresentativeUserId,Guid Version);
public sealed record BranchEdit(string Name,string? Code,string? Type,string? City,string? District,string? Address,string? Phone,string? Email,string? Description,string? Governorate,string? GooglePlaceId,decimal? Latitude,decimal? Longitude,bool Active,bool DetailsComplete,IReadOnlyList<string> Services);
public sealed record BranchData(Guid Id,Guid OrganizationId,BranchEdit Fields,string Status,bool IsPublished,DateTimeOffset? CreatedAt,DateTimeOffset? UpdatedAt,Guid Version,long HoursRevision,bool HasSchedule);
public sealed record RepresentativeEdit(string AccountId,IReadOnlyList<Guid>? BranchIds,MembershipPermissions Permissions,string Reason,bool Primary);
public sealed record MemberData(Guid Id,string AccountId,string Role,bool Active,bool AllBranches,IReadOnlyList<Guid> BranchIds,MembershipPermissions Permissions,Guid Version);
public sealed record AssignableAccount(string Id,string? Email,string? Name,string Role);
public sealed record OrganizationMemberData(Guid OrganizationId,MemberData Membership);
public interface ICatalogManagement
{
    Task<CatalogPage<OrganizationData>> OrganizationsAsync(ManagementActor actor,int page,int pageSize,CancellationToken ct);
    Task<CatalogPage<AssignableAccount>> AccountsAsync(ManagementActor actor,int page,int pageSize,CancellationToken ct);
    Task<CatalogPage<OrganizationMemberData>> AllMembersAsync(ManagementActor actor,int page,int pageSize,CancellationToken ct);
    Task<OrganizationData> OrganizationAsync(ManagementActor actor,Guid id,CancellationToken ct);
    Task<OrganizationData> SaveOrganizationAsync(ManagementActor actor,Guid? id,Guid? expected,OrganizationEdit input,Guid? creationKey,CancellationToken ct);
    Task<OrganizationData> ReviewOrganizationAsync(ManagementActor actor,Guid id,Guid expected,string status,string approvalStatus,string reason,CancellationToken ct);
    Task ArchiveOrganizationAsync(ManagementActor actor,Guid id,Guid expected,string reason,CancellationToken ct);
    Task<IReadOnlyList<MemberData>> MembersAsync(ManagementActor actor,Guid organization,CancellationToken ct);
    Task<MemberData> AssignAsync(ManagementActor actor,Guid organization,Guid? expected,bool create,RepresentativeEdit input,CancellationToken ct);
    Task RevokeAsync(ManagementActor actor,Guid organization,Guid membership,Guid expected,string reason,CancellationToken ct);
    Task<IReadOnlyList<BranchData>> BranchesAsync(ManagementActor actor,Guid organization,CancellationToken ct);
    Task<CatalogPage<BranchData>> AllBranchesAsync(ManagementActor actor,int page,int pageSize,CancellationToken ct);
    Task<BranchData> BranchAsync(ManagementActor actor,Guid id,CancellationToken ct);
    Task<BranchData> SaveBranchAsync(ManagementActor actor,Guid organization,Guid? id,Guid? expected,BranchEdit input,Guid? creationKey,CancellationToken ct);
    Task DeleteDraftAsync(ManagementActor actor,Guid id,Guid expected,CancellationToken ct);
}
