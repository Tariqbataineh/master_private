using System.Data;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Catalog;
using Wusool.Domain.Schema.Communication;
using Wusool.Infrastructure.Profiles;

namespace Wusool.Infrastructure.Catalog;
public sealed partial class OrganizationPortal
{
 const string SupportFilePurpose="private-organization-support";
 async Task<object> SupportList(string owner,CancellationToken ct)
 {
  var context=await Context(owner,ct);var rows=await db.Set<SupportRequest>().AsNoTracking().Where(r=>r.OrganizationId==context.OrganizationId&&r.RequesterId==owner).OrderByDescending(r=>r.CreatedAt).ThenBy(r=>r.Id).Select(r=>new{r.Id,r.Subject,r.Description,status=r.Status,r.CreatedAt,r.Version}).ToListAsync(ct);var ids=rows.Select(r=>r.Id).ToArray();
  var attachments=await db.Set<SupportAttachment>().AsNoTracking().Where(a=>ids.Contains(a.RequestId)).Join(db.MediaAssets.AsNoTracking(),a=>a.MediaAssetId,m=>m.Id,(a,m)=>new{a.Id,a.RequestId,name=m.OriginalName,m.Length,m.ScanState}).ToListAsync(ct);var byRequest=attachments.ToLookup(a=>a.RequestId);
  return new{items=rows.Select(r=>new{r.Id,r.Subject,r.Description,r.status,r.CreatedAt,r.Version,attachments=byRequest[r.Id].Select(a=>new{a.Id,a.name,a.Length,a.ScanState}).ToArray()}).ToArray()};
 }
 static void ValidateSupport(CvUpload upload)
 {
  try{if(Path.GetExtension(upload.Name).ToLowerInvariant()==".pdf")CvContent.Validate(upload);else if(Path.GetExtension(upload.Name).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png")UserMedia.Validate(upload.Name,upload.Type,upload.Bytes);else throw Invalid("Only JPG, PNG and PDF support attachments are accepted.");}
  catch(ProfileFailure e){throw new ResourceFailure(e.Status,e.Code,e.Message);}
 }
 public async Task<object> AttachSupportAsync(string owner,Guid request,Guid expected,CvUpload upload,CancellationToken ct)
 {
  var context=await Context(owner,ct);ValidateSupport(upload);var hash=SHA256.HashData(upload.Bytes);
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var row=await db.Set<SupportRequest>().SingleOrDefaultAsync(r=>r.Id==request&&r.RequesterId==owner&&r.OrganizationId==context.OrganizationId,ct)??throw Missing();
  if(row.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Support request changed; reload before attaching.");
  var old=await db.Set<SupportAttachment>().Where(a=>a.RequestId==request).Join(db.MediaAssets,a=>a.MediaAssetId,m=>m.Id,(a,m)=>new{a.Id,a.Version,Media=m}).ToListAsync(ct);
  var existing=old.SingleOrDefault(x=>x.Media.ContentHash!=null&&CryptographicOperations.FixedTimeEquals(x.Media.ContentHash,hash)&&x.Media.OriginalName==upload.Name&&x.Media.ContentType==upload.Type);
  if(existing!=null){await tx.CommitAsync(ct);return new{existing.Id,existing.Version,requestVersion=row.Version,scanState=existing.Media.ScanState};}
  if(old.Count!=0)throw new ResourceFailure(409,"ATTACHMENT_EXISTS","The original support form accepts one attachment; existing evidence is preserved.");
  var key=await files.WriteAsync(upload.Bytes,ct);bool committed=false,commitStarted=false;
  try{
   var asset=new MediaAsset{StorageKey=key,OriginalName=upload.Name,ContentType=upload.Type,Length=upload.Bytes.Length,ContentHash=hash,UploadedById=owner,ScanState="not-scanned",AvailabilityState=SupportFilePurpose};
   var attachment=new SupportAttachment{RequestId=request,MediaAssetId=asset.Id};db.AddRange(asset,attachment);row.Version=Guid.NewGuid();Audit(owner,"attach-private-support-evidence","support-request",request);await db.SaveChangesAsync(ct);commitStarted=true;await tx.CommitAsync(ct);committed=true;await files.ConfirmAsync(key,ct);
   return new{attachment.Id,attachment.Version,requestVersion=row.Version,scanState=asset.ScanState};
  }catch{if(!committed&&!commitStarted){await tx.RollbackAsync(CancellationToken.None);await files.DeleteAsync(key,CancellationToken.None);}throw;}
 }
 public async Task<CvUpload> DownloadSupportAttachmentAsync(string owner,Guid attachment,CancellationToken ct)
 {
  var context=await Context(owner,ct);
  var media=await db.Set<SupportAttachment>().AsNoTracking().Where(a=>a.Id==attachment).Join(db.Set<SupportRequest>().Where(r=>r.RequesterId==owner&&r.OrganizationId==context.OrganizationId),a=>a.RequestId,r=>r.Id,(a,r)=>a.MediaAssetId).Join(db.MediaAssets.AsNoTracking(),id=>id,m=>m.Id,(_,m)=>new{m.StorageKey,m.OriginalName,m.ContentType,m.Length,m.ContentHash,m.AvailabilityState}).SingleOrDefaultAsync(ct)??throw Missing();
  if(media.AvailabilityState!=SupportFilePurpose||media.StorageKey==null||media.OriginalName==null||media.ContentType==null||media.ContentHash==null)throw new ResourceFailure(409,"UNVERIFIED_MEDIA","Private uploaded bytes are not verified.");
  var bytes=await files.ReadAsync(media.StorageKey,ct);if(bytes.LongLength!=media.Length||!CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes),media.ContentHash))throw new ResourceFailure(503,"CORRUPT_MEDIA","Stored attachment integrity failed.");var result=new CvUpload(media.OriginalName,media.ContentType,bytes);ValidateSupport(result);return result;
 }
}
