using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Catalog;
namespace Wusool.Infrastructure.Catalog;
public sealed partial class OrganizationPortal
{
 public async Task<object> MediaLibraryAsync(string owner,CancellationToken ct)
 {
  var c=await Context(owner,ct);var query=Branches(c);var branches=await query.OrderBy(b=>b.Name).Select(b=>new{b.Id,b.Name,b.City,b.Address,b.Status,b.UpdatedAt}).ToListAsync(ct);
  var media=await db.Set<BranchMedia>().AsNoTracking().Where(b=>query.Any(s=>s.Id==b.BranchId)).Join(db.MediaAssets.AsNoTracking(),b=>b.MediaAssetId,m=>m.Id,(b,m)=>new{b.Id,b.BranchId,mediaId=m.Id,b.Kind,b.Caption,b.IsPublished,b.CreatedAt,name=m.OriginalName,m.ContentType,m.Length,m.ScanState,hasStoredReference=m.StorageKey!=null&&m.ContentHash!=null&&db.PrivateStoredFiles.Any(f=>f.StorageKey==m.StorageKey&&!f.IsRetired&&f.Size==m.Length)}).ToListAsync(ct);
  return new{branches,media,requiredPhotoPolicyKnown=false};
 }
}
