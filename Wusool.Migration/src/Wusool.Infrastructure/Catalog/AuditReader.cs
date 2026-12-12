using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Communication;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed class AuditReader(WusoolDbContext db):IAuditReader
{
    public async Task<CatalogPage<AuditData>> ListAsync(string? resourceType,string? resourceId,int page,int pageSize,CancellationToken ct)
    {
        var q=db.Set<AuditEvent>().AsNoTracking();
        if(resourceType is not null)q=q.Where(a=>a.ResourceType==resourceType);
        if(resourceId is not null)q=q.Where(a=>a.ResourceId==resourceId);
        var total=await q.CountAsync(ct);
        var rows=await q.OrderByDescending(a=>a.OccurredAt).ThenBy(a=>a.Id).Skip((page-1)*pageSize).Take(pageSize)
            .Select(a=>new AuditData(a.Id,a.ActorId,a.Action,a.ResourceType,a.ResourceId,a.OccurredAt)).ToListAsync(ct);
        return new(rows,total,page,pageSize);
    }
}
