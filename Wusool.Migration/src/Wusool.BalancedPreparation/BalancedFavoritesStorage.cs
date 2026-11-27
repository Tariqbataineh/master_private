using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
namespace Wusool.BalancedPreparation;

// Prepared storage replacement only. Existing MVC/CSRF contracts are unchanged.
public sealed class BalancedFavoritesStorage(BalancedPreparationDbContext db)
{
 internal IQueryable<Branch> Published()=>db.Set<Branch>().AsNoTracking().Where(b=>
  b.Name.Trim()!=""&&((b.City!=null&&b.City.Trim()!="")||(b.Address!=null&&b.Address.Trim()!=""))&&
  b.Active&&b.IsPublished&&!b.IsDeleted&&(b.Status=="approved"||b.Status=="published")&&
  !b.Organization.IsDeleted&&b.Organization.Status=="active"&&b.Organization.ApprovalStatus=="approved");
 public IQueryable<PortalFavorite> Page(ClaimsPrincipal principal,int page=1,int size=100)
 {
  var owner=BalancedCompatibility.Actor(principal,"User");BalancedCompatibility.Page(page,size);
  // Branch correlation is translated into SQL, never an implicit per-item fetch.
  return db.Set<SavedItem>().AsNoTracking().Where(x=>x.UserId==owner).OrderBy(x=>x.Id).Skip((page-1)*size).Take(size)
   .Select(x=>new PortalFavorite(x.Kind,x.TargetId,x.Kind=="branch"?x.BranchId:x.Kind=="service"?db.Set<TicketService>().Where(s=>s.Id==x.TicketServiceId).Select(s=>(Guid?)s.BranchId).Single():null));
 }
 public async Task<IReadOnlyList<PortalFavorite>> FavoritesAsync(ClaimsPrincipal principal,CancellationToken ct)
 {
  var result=new List<PortalFavorite>();
  for(var page=1;;page++)
  {
   var rows=await Page(principal,page,100).ToListAsync(ct);result.AddRange(rows);
   if(rows.Count<100)return result.OrderBy(x=>x.Kind switch{"organization"=>0,"service"=>1,"catalog-service"=>2,_=>3}).ToArray();
  }
 }
 public async Task SetAsync(ClaimsPrincipal principal,string kind,Guid id,bool saved,CancellationToken ct)
 {
  var owner=BalancedCompatibility.Actor(principal,"User");
  if(kind is not("organization" or "service" or "catalog-service" or "branch"))throw new ResourceFailure(400,"VALIDATION_ERROR","Unknown favorite resource type.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var row=await db.Set<SavedItem>().SingleOrDefaultAsync(x=>x.UserId==owner&&x.Kind==kind&&x.TargetId==id,ct);
  var visible=Published();
  if(saved)
  {
   var allowed=kind switch
   {
    "organization"=>await visible.AnyAsync(b=>b.OrganizationId==id,ct),
    "branch"=>await visible.AnyAsync(b=>b.Id==id,ct),
    "catalog-service"=>await db.Set<CatalogService>().AnyAsync(s=>s.Id==id&&s.Active&&visible.Any(b=>b.OrganizationId==s.OrganizationId),ct),
    _=>await db.Set<TicketService>().AnyAsync(s=>s.Id==id&&s.Active&&s.IsPublished&&!s.IsRemoved&&s.Status=="published"&&visible.Any(b=>b.Id==s.BranchId),ct)
   };
   if(!allowed)throw new ResourceFailure(404,"NOT_FOUND","The resource is unavailable to this account.");
   if(row is null)db.Add(BalancedCompatibility.Native(principal,kind,id,DateTimeOffset.UtcNow));
  }
  else if(row is not null)db.Remove(row); // Unsave remains possible after unpublication.
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
 }
}
