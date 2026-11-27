using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed class CatalogReader(WusoolDbContext db):ICatalogReader
{
    // Exact positive publication predicate from services/core.js visibleBranch.
    // No demo score, coordinate, image, rating or default organization is synthesized.
    public static IQueryable<Branch> Published(WusoolDbContext db)=>db.Set<Branch>().AsNoTracking().Where(b=>
        b.Name.Trim()!="" && ((b.City!=null&&b.City.Trim()!="")||(b.Address!=null&&b.Address.Trim()!="")) &&
        b.Active&&b.IsPublished&&!b.IsDeleted&&(b.Status=="approved"||b.Status=="published")&&
        !b.Organization.IsDeleted&&b.Organization.Status=="active"&&b.Organization.ApprovalStatus=="approved");
    private IQueryable<PublicPlace> Projection(IQueryable<Branch> query)=>query.Select(b=>new PublicPlace(
        b.Id,b.OrganizationId,b.Organization.Name+" — "+b.Name,b.Name,b.Organization.Name,b.City,b.Address,b.Latitude,b.Longitude,b.Organization.Type,
        db.Set<TicketService>().Where(s=>s.BranchId==b.Id&&!s.IsRemoved&&s.Active&&s.IsPublished&&s.Status=="published").OrderBy(s=>s.Name).ThenBy(s=>s.Id)
            .Select(s=>new PublicService(s.Id,s.Name,s.Description,s.Category)).ToList()));
    public async Task<CatalogPage<PublicPlace>> PlacesAsync(string? search,int page,int pageSize,CancellationToken ct)
    {
        var q=Published(db);
        if(!string.IsNullOrWhiteSpace(search)){var term=search.Trim();q=q.Where(b=>b.Name.Contains(term)||b.Organization.Name.Contains(term)||(b.City!=null&&b.City.Contains(term)));}
        var total=await q.CountAsync(ct);
        var rows=await Projection(q.OrderBy(b=>b.Organization.Name).ThenBy(b=>b.Name).ThenBy(b=>b.Id).Skip((page-1)*pageSize).Take(pageSize)).ToListAsync(ct);
        return new(rows,total,page,pageSize);
    }
    public Task<PublicPlace?> PlaceAsync(Guid id,CancellationToken ct)=>Projection(Published(db).Where(b=>b.Id==id)).SingleOrDefaultAsync(ct);
    public async Task<CatalogPage<PublicOrganization>> OrganizationsAsync(int page,int pageSize,CancellationToken ct)
    {
        // Only organizations with a genuinely published branch enter the public catalog.
        var ids=Published(db).Select(b=>b.OrganizationId);
        var q=db.Set<Organization>().AsNoTracking().Where(o=>ids.Contains(o.Id));
        var total=await q.CountAsync(ct);
        var rows=await q.OrderBy(o=>o.Name).ThenBy(o=>o.Id).Skip((page-1)*pageSize).Take(pageSize)
            .Select(o=>new PublicOrganization(o.Id,o.Name,o.Type,o.PublicDescription,o.City,o.Address,o.ContactPhone)).ToListAsync(ct);
        return new(rows,total,page,pageSize);
    }
}

