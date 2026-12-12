using Wusool.Application.Catalog;

namespace Wusool.Application.Communication;

public sealed record AuditData(Guid Id,string ActorId,string Action,string EntityType,string EntityId,DateTimeOffset Timestamp);
public interface IAuditReader
{
    Task<CatalogPage<AuditData>> ListAsync(string? resourceType,string? resourceId,int page,int pageSize,CancellationToken ct);
}
