using System.Data;
using System.Data.Common;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Billing;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Catalog;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Web.Controllers.Api;

[Authorize(Roles="Admin,Organization"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class CatalogImagesController(WusoolDbContext db,IProfileFileStore files,IOrganizationAccess access,ISubscriptions subscriptions):ApiControllerBase
{
    const string Private="catalog-image-private",Public="catalog-image-public",Archived="catalog-image-archived";
    string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity required.");
    sealed record Resource(Guid Organization,Guid? Branch=null,Guid? Service=null,int? Declared=null,Guid? CatalogService=null);
    async Task<Resource> Scope(string kind,Guid id,int? position,bool write,CancellationToken ct)
    {
        Resource r;
        if(kind=="organization"&&position==null)r=new(id);
        else if(kind=="catalog-service"&&position==null){var service=await db.Set<CatalogService>().AsNoTracking().Where(s=>s.Id==id).Select(s=>new{s.OrganizationId}).SingleOrDefaultAsync(ct)??throw Missing();r=new(service.OrganizationId,CatalogService:id);}
        else if(kind=="branch"&&position==null){var b=await db.Set<Branch>().AsNoTracking().Where(b=>b.Id==id&&!b.IsDeleted).Select(b=>new{b.OrganizationId}).SingleOrDefaultAsync(ct)??throw Missing();r=new(b.OrganizationId,id);}
        else if(kind=="service"&&position==null){var s=await db.Set<TicketService>().AsNoTracking().Where(s=>s.Id==id&&!s.IsRemoved).Select(s=>new{s.OrganizationId,s.BranchId}).SingleOrDefaultAsync(ct)??throw Missing();r=new(s.OrganizationId,s.BranchId,id);}
        else if(kind=="declared"&&position>=0){var b=await db.Set<Branch>().AsNoTracking().Where(b=>b.Id==id&&!b.IsDeleted&&b.DeclaredServices.Any(s=>s.Position==position)).Select(b=>new{b.OrganizationId}).SingleOrDefaultAsync(ct)??throw Missing();r=new(b.OrganizationId,id,null,position);}
        else throw Missing();
        if(r.Branch is Guid branchScope&&!await db.Set<Branch>().AnyAsync(b=>b.Id==branchScope&&!b.IsDeleted&&b.OrganizationId==r.Organization,ct))throw Missing();
        if(!await db.Set<Organization>().AnyAsync(o=>o.Id==r.Organization&&!o.IsDeleted,ct))throw Missing();
        if(!User.IsInRole("Admin"))
        {
            var c=await access.ContextAsync(Actor,ct);
            if(c==null||c.OrganizationId!=r.Organization||c.OrganizationStatus!="active"||c.ApprovalStatus!="approved"||(!c.AllBranches&&(r.Branch==null||!c.BranchIds.Contains(r.Branch.Value))))throw Missing();
            if(write&&(!c.Permissions.ServiceManagement||!await subscriptions.AllowsAsync(r.Organization,"serviceManagement",ct)))throw new ResourceFailure(403,"ENTITLEMENT_REQUIRED","Service-management permission and entitlement required.");
        }
        return r;
    }
    IQueryable<MediaAsset> Images(Resource r)=>db.MediaAssets.Where(m=>m.CatalogOrganizationId==r.Organization&&m.CatalogBranchId==r.Branch&&m.CatalogTicketServiceId==r.Service&&m.CatalogDeclaredPosition==r.Declared&&m.CatalogServiceId==r.CatalogService);
    static ResourceFailure Missing()=>new(404,"NOT_FOUND","Image resource unavailable in this scope.");
    async Task<IActionResult> Run(Func<Task<IActionResult>> fn)
    {
        try{if(!ModelState.IsValid||Request.Query.Any(q=>q.Key!="position"||q.Value.Count!=1))return BadRequest();return await fn();}
        catch(ResourceFailure e){return StatusCode(e.Status,new{code=e.Code,message=e.Message});}
        catch(DbUpdateConcurrencyException){return StatusCode(412,new{code="CONFLICT",message="Image changed; reload."});}
        catch(Exception e)when(e is DbException or DbUpdateException or IOException or UnauthorizedAccessException){return StatusCode(503,new{code="IMAGE_STORAGE_UNAVAILABLE",message="SQL image persistence not confirmed; verify before retrying."});}
    }
    void Audit(string action,Guid id)=>db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=Actor,Action=action,ResourceType="media",ResourceId=id.ToString(),OccurredAt=DateTimeOffset.UtcNow});
    object Metadata(MediaAsset m)=>new{m.Id,m.Version,name=m.OriginalName,m.ContentType,m.Length,isPublic=m.AvailabilityState==Public,url="/api/catalog-images/files/"+m.Id,publicUrl=m.AvailabilityState==Public?"/api/catalog-images/public/"+m.Id:null};
    [HttpGet("/api/catalog-images/{kind}/{id:guid}")]
    public Task<IActionResult> List(string kind,Guid id,int? position,CancellationToken ct)=>Run(async()=>{var r=await Scope(kind,id,position,false,ct);var rows=await Images(r).AsNoTracking().Where(m=>m.AvailabilityState==Private||m.AvailabilityState==Public).OrderByDescending(m=>m.CreatedAt).ThenBy(m=>m.Id).Take(20).ToListAsync(ct);return Ok(new{items=rows.Select(Metadata),maximumImages=20});});
    [HttpPost("/api/catalog-images/{kind}/{id:guid}"),ValidateAntiForgeryToken,RequestSizeLimit(9000000),RequestFormLimits(MultipartBodyLengthLimit=9000000)]
    public Task<IActionResult> Upload(string kind,Guid id,int? position,CancellationToken ct)=>Run(async()=>
    {
        var r=await Scope(kind,id,position,true,ct);
        if(!Guid.TryParseExact(Request.Headers["Idempotency-Key"],"D",out var command)||command==Guid.Empty||!Request.HasFormContentType)return BadRequest();
        var form=await Request.ReadFormAsync(ct);
        if(form.Files.Count!=1||form.Files[0].Name!="file"||form.Any(x=>x.Key!="confirmPublic"||x.Value.Count!=1)||!bool.TryParse(form["confirmPublic"],out var publish))return BadRequest();
        var file=form.Files[0];if(file.Length is <1 or >UserMedia.MaximumBytes)return StatusCode(413);
        using var buffer=new MemoryStream();await file.CopyToAsync(buffer,ct);var bytes=buffer.ToArray();Wusool.Web.AI.VisionImages.Validate(file.FileName,file.ContentType,bytes);var hash=SHA256.HashData(bytes);
        var mediaId=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"catalog-image|{Actor}|{kind}|{id}|{position}|{command}")).AsSpan(0,16));
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(r.Branch is Guid branch)await CatalogLimits.LockBranch(db,branch,ct);else await CatalogLimits.LockOrganization(db,r.Organization,ct);
        if(r.Declared is int declaredPosition && r.Branch is Guid declaredBranch &&
           await db.Set<BranchDeclaredService>().AnyAsync(s=>s.BranchId==declaredBranch && s.Position==declaredPosition && s.IsArchived,ct))
            throw new ResourceFailure(409,"DECLARED_SERVICE_ARCHIVED","Cannot upload new images to an archived declared service.");
        var old=await Images(r).SingleOrDefaultAsync(m=>m.Id==mediaId,ct);
        if(old!=null){if(old.ContentHash==null||!CryptographicOperations.FixedTimeEquals(old.ContentHash,hash)||old.OriginalName!=file.FileName||old.ContentType!=file.ContentType||old.AvailabilityState!=(publish?Public:Private))return Conflict(new{code="IDEMPOTENCY_CONFLICT"});await Verified(old,ct);await tx.CommitAsync(ct);return Ok(Metadata(old));}
        if(await Images(r).CountAsync(m=>m.AvailabilityState==Private||m.AvailabilityState==Public,ct)>=20)throw new ResourceFailure(409,"IMAGE_LIMIT","Archive an existing image before uploading more than 20 images.");
        string? key=null;var commitStarted=false;
        try
        {
            key=await files.WriteAsync(bytes,ct);
            var m=new MediaAsset{Id=mediaId,CatalogOrganizationId=r.Organization,CatalogBranchId=r.Branch,CatalogTicketServiceId=r.Service,CatalogDeclaredPosition=r.Declared,CatalogServiceId=r.CatalogService,StorageKey=key,OriginalName=file.FileName,ContentType=file.ContentType,Length=bytes.LongLength,ContentHash=hash,UploadedById=Actor,AvailabilityState=publish?Public:Private,ScanState="not-scanned"};
            db.Add(m);Audit(publish?"upload-public-catalog-image":"upload-private-catalog-image",mediaId);await db.SaveChangesAsync(ct);commitStarted=true;await tx.CommitAsync(ct);await files.ConfirmAsync(key,ct);return Ok(Metadata(m));
        }
        catch{if(key!=null&&!commitStarted){await tx.RollbackAsync(CancellationToken.None);await files.DeleteAsync(key,CancellationToken.None);}throw;}
    });
    async Task<byte[]> Verified(MediaAsset m,CancellationToken ct)
    {
        if(m.StorageKey==null||m.ContentHash==null||m.OriginalName==null||m.ContentType==null||m.Length is <1 or >UserMedia.MaximumBytes)throw Missing();
        var bytes=await files.ReadAsync(m.StorageKey,ct);
        if(bytes.LongLength!=m.Length||!CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes),m.ContentHash))throw new IOException("SQL image integrity mismatch.");
        Wusool.Web.AI.VisionImages.Validate(m.OriginalName,m.ContentType,bytes);return bytes;
    }
    async Task<Resource> StoredScope(MediaAsset m,bool write,CancellationToken ct)=>m.CatalogServiceId is Guid catalog?await Scope("catalog-service",catalog,null,write,ct):m.CatalogTicketServiceId is Guid service?await Scope("service",service,null,write,ct):m.CatalogDeclaredPosition is int position&&m.CatalogBranchId is Guid declaredBranch?await Scope("declared",declaredBranch,position,write,ct):m.CatalogBranchId is Guid branch?await Scope("branch",branch,null,write,ct):m.CatalogOrganizationId is Guid org?await Scope("organization",org,null,write,ct):throw Missing();
    [HttpGet("/api/catalog-images/files/{id:guid}")]
    public Task<IActionResult> Download(Guid id,CancellationToken ct)=>Run(async()=>{var m=await db.MediaAssets.AsNoTracking().SingleOrDefaultAsync(m=>m.Id==id&&(m.AvailabilityState==Private||m.AvailabilityState==Public),ct)??throw Missing();await StoredScope(m,false,ct);return File(await Verified(m,ct),m.ContentType!);});
    IQueryable<MediaAsset> PublishedImages()=>db.MediaAssets.AsNoTracking().Where(m=>m.AvailabilityState==Public&&(m.CatalogServiceId==null||db.Set<CatalogService>().Any(s=>s.Id==m.CatalogServiceId&&s.Active))&&db.Set<Organization>().Any(o=>o.Id==m.CatalogOrganizationId&&!o.IsDeleted&&o.Status=="active"&&o.ApprovalStatus=="approved")&&(m.CatalogBranchId==null||db.Set<Branch>().Any(b=>b.Id==m.CatalogBranchId&&!b.IsDeleted&&b.Active&&b.IsPublished&&b.Status=="published"))&&(m.CatalogTicketServiceId==null||db.Set<TicketService>().Any(s=>s.Id==m.CatalogTicketServiceId&&s.Active&&!s.IsRemoved&&s.IsPublished&&s.Status=="published"))&&(m.CatalogDeclaredPosition==null||db.Set<BranchDeclaredService>().Any(s=>s.BranchId==m.CatalogBranchId&&s.Position==m.CatalogDeclaredPosition&&!s.IsArchived)));
    [AllowAnonymous,HttpGet("/api/catalog-images/public/{kind}/{id:guid}/list")]
    public Task<IActionResult> PublishedList(string kind,Guid id,int? position,CancellationToken ct)=>Run(async()=>
    {
        var query=PublishedImages();
        query=kind switch{
            "organization" when position==null=>query.Where(m=>m.CatalogOrganizationId==id&&m.CatalogBranchId==null&&m.CatalogServiceId==null),
            "branch" when position==null=>query.Where(m=>m.CatalogBranchId==id&&m.CatalogTicketServiceId==null&&m.CatalogDeclaredPosition==null),
            "service" when position==null=>query.Where(m=>m.CatalogTicketServiceId==id),
            "catalog-service" when position==null=>query.Where(m=>m.CatalogServiceId==id),
            "declared" when position>=0=>query.Where(m=>m.CatalogBranchId==id&&m.CatalogDeclaredPosition==position),
            _=>throw Missing()};
        return Ok(new{items=await query.OrderByDescending(m=>m.CreatedAt).ThenBy(m=>m.Id).Take(20).Select(m=>new{m.Id,name=m.OriginalName,url="/api/catalog-images/public/"+m.Id}).ToArrayAsync(ct)});
    });
    [AllowAnonymous,HttpGet("/api/catalog-images/public/{id:guid}")]
    public Task<IActionResult> PublicImage(Guid id,CancellationToken ct)=>Run(async()=>
    {
        var m=await PublishedImages().SingleOrDefaultAsync(m=>m.Id==id,ct)??throw Missing();
        return File(await Verified(m,ct),m.ContentType!);
    });
    [HttpPost("/api/catalog-images/{id:guid}/archive"),ValidateAntiForgeryToken,RequestSizeLimit(1024)]
    public Task<IActionResult> Archive(Guid id,CancellationToken ct)=>Run(async()=>
    {
        var tag=Request.Headers.IfMatch.ToString();if(tag.Length==0)return StatusCode(428);if(tag.Length!=34||tag[0]!='"'||tag[^1]!='"'||!Guid.TryParseExact(tag[1..^1],"N",out var expected))return BadRequest();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var m=await db.MediaAssets.SingleOrDefaultAsync(m=>m.Id==id&&(m.AvailabilityState==Private||m.AvailabilityState==Public),ct)??throw Missing();await StoredScope(m,true,ct);if(m.Version!=expected)return StatusCode(412);
        m.AvailabilityState=Archived;m.Version=Guid.NewGuid();Audit("archive-catalog-image-retain-bytes",id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(new{archived=true,bytesRetained=true,m.Id,m.Version});
    });
    [HttpGet("/api/catalog-image-resources/organizations/{id:guid}/services")]
    public Task<IActionResult> OrganizationServices(Guid id,CancellationToken ct)=>Run(async()=>{await Scope("organization",id,null,false,ct);return Ok(new{items=await db.Set<CatalogService>().AsNoTracking().Where(s=>s.OrganizationId==id).OrderBy(s=>s.Name).Select(s=>new{s.Id,s.Name,s.Active}).ToArrayAsync(ct)});});
    [HttpGet("/api/catalog-capacity/{kind}/{id:guid}")]
    public Task<IActionResult> Capacity(string kind,Guid id,CancellationToken ct)=>Run(async()=>
    {
        var r=await Scope(kind,id,null,false,ct);
        var activeBranches=await db.Set<Branch>().AsNoTracking().CountAsync(b=>b.OrganizationId==r.Organization&&b.Active&&!b.IsDeleted,ct);
        var active=r.Branch is Guid b&&await db.Set<Branch>().AnyAsync(x=>x.Id==b&&x.Active&&!x.IsDeleted,ct);
        var tickets=r.Branch is Guid branch?await db.Set<TicketService>().AsNoTracking().Where(s=>s.BranchId==branch&&s.Active&&!s.IsRemoved).Select(s=>s.Name).ToArrayAsync(ct):[];
        var declared=r.Branch is Guid d?await db.Set<BranchDeclaredService>().AsNoTracking().Where(s=>s.BranchId==d&&!s.IsArchived).OrderBy(s=>s.Position).Select(s=>new{s.Position,s.Name}).ToArrayAsync(ct):[];
        var branchLimit = await CatalogLimits.BranchAllowance(db, r.Organization, ct);
        return Ok(new{maximumActiveBranches=branchLimit,maximumDistinctServices=4,activeBranches,currentBranchActive=active,activeTicketNames=tickets,activeDeclaredNames=declared.Select(s=>s.Name),declaredServices=declared,distinctServices=tickets.Concat(declared.Select(s=>s.Name)).Select(CatalogLimits.Key).Distinct().Count()});
    });
}
