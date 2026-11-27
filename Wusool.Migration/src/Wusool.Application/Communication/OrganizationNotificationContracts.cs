using Wusool.Application.Catalog;

namespace Wusool.Application.Communication;

public sealed record OrganizationNotice(Guid Id,string Type,string Title,string Message,DateTimeOffset CreatedAt,bool IsRead,Guid Version);
public sealed record OrganizationNoticeChange(Guid Id,Guid Version,string Action);
public sealed record OrganizationNoticeState(Guid Id,Guid Version,bool IsRead,bool IsDeleted);
public interface IOrganizationNotifications
{
    Task<CatalogPage<OrganizationNotice>> ListAsync(string owner,int page,int pageSize,CancellationToken ct);
    Task<IReadOnlyList<OrganizationNoticeState>> ChangeAsync(string owner,IReadOnlyList<OrganizationNoticeChange> changes,CancellationToken ct);
}
