using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;
public sealed class UserMedia(WusoolDbContext db,IProfileFileStore files):IUserMedia
{
 public const int MaximumBytes=8*1024*1024;
 public static void Validate(string filename,string type,byte[] b)
 {
  if(b.Length==0||b.Length>MaximumBytes)throw new ResourceFailure(413,"FILE_TOO_LARGE","Image must be 1 byte to 8 MiB.");
  if(filename.Length is 0 or >180||filename.IndexOfAny(Path.GetInvalidFileNameChars())>=0||filename.Contains('/')||filename.Contains('\\')||filename.Any(char.IsControl))throw new ResourceFailure(400,"INVALID_FILENAME","Invalid attachment filename.");
  var ext=Path.GetExtension(filename).ToLowerInvariant();var valid=false;
  if(type=="image/png"&&ext==".png"&&b.Length>=45&&b.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))
  {
   var p=8;var first=true;var end=false;var data=false;
   while(p+12<=b.Length)
   {
    var length=BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(p,4));if(length>MaximumBytes||p+12L+length>b.Length)break;var n=(int)length;var kind=Encoding.ASCII.GetString(b,p+4,4);
    if(first&&(kind!="IHDR"||n!=13||BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(p+8,4))==0||BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(p+12,4))==0))break;
    uint crc=0xffffffff;foreach(var x in b.AsSpan(p+4,n+4)){crc^=x;for(int bit=0;bit<8;bit++)crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0u);}
    if((crc^0xffffffff)!=BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(p+8+n,4)))break;
    if(kind=="IDAT"&&n>0)data=true;p+=n+12;first=false;if(kind=="IEND"){end=n==0&&p==b.Length&&data;break;}
   }valid=end;
  }
  else if(type=="image/jpeg"&&ext is ".jpg" or ".jpeg")
  {
   if(b.Length>12&&b[0]==255&&b[1]==216&&b[^2]==255&&b[^1]==217){int p=2;bool frame=false;
    while(p+4<b.Length&&b[p++]==255){while(p<b.Length&&b[p]==255)p++;if(p>=b.Length)break;var marker=b[p++];if(p+2>b.Length)break;int n=BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(p,2));if(n<2||p+n>b.Length)break;
     if(marker is 0xc0 or 0xc1 or 0xc2 or 0xc3 or 0xc5 or 0xc6 or 0xc7 or 0xc9 or 0xca or 0xcb or 0xcd or 0xce or 0xcf)frame=n>=8&&BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(p+3,2))>0&&BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(p+5,2))>0;
     if(marker==0xda){valid=frame&&p+n<b.Length-2;break;}p+=n;
    }
   }
  }
  else if(type=="image/webp"&&ext==".webp")valid=b.Length>=20&&Encoding.ASCII.GetString(b,0,4)=="RIFF"&&Encoding.ASCII.GetString(b,8,4)=="WEBP"&&BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(4,4))+8L==b.Length&&new[]{"VP8 ","VP8L","VP8X"}.Contains(Encoding.ASCII.GetString(b,12,4));
  if(!valid)throw new ResourceFailure(415,"UNSUPPORTED_FILE","Extension, MIME and image-container signature must agree. SVG/HTML are not accepted.");
 }
 static UserMediaData Dto(MediaAsset m)=>new(m.Id,m.OriginalName!,m.ContentType!,m.Length!.Value,"/api/users/me/media/"+m.Id+"/download",true);
 public async Task<UserMediaData> UploadAsync(string owner,Guid command,string purpose,string filename,string contentType,byte[] bytes,CancellationToken ct)
 {
  if(purpose is not("review" or "accessibility-report")||command==Guid.Empty)throw new ResourceFailure(400,"VALIDATION_ERROR","An explicit attachment purpose and idempotency key are required.");Validate(filename,contentType,bytes);
  var hash=SHA256.HashData(bytes);var id=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(owner+"|"+purpose+"|"+command)).AsSpan(0,16));
  var old=await db.MediaAssets.AsNoTracking().SingleOrDefaultAsync(m=>m.Id==id,ct);
  if(old is not null){if(old.UploadedById!=owner||old.AvailabilityState!="private-"+purpose||old.OriginalName!=filename||old.ContentType!=contentType||old.ContentHash is null||!old.ContentHash.SequenceEqual(hash))throw new ResourceFailure(409,"IDEMPOTENCY_CONFLICT","This upload key already has different contents.");await DownloadAsync(owner,id,ct);await files.ConfirmAsync(old.StorageKey!,ct);return Dto(old);}
  await using var tx=await db.Database.BeginTransactionAsync(ct);var key=await files.WriteAsync(bytes,ct);bool committed=false;
  try{
   var m=new MediaAsset{Id=id,StorageKey=key,OriginalName=filename,ContentType=contentType,Length=bytes.LongLength,ContentHash=hash,UploadedById=owner,AvailabilityState="private-"+purpose,ScanState="not-scanned"};db.MediaAssets.Add(m);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);committed=true;await files.ConfirmAsync(key,ct);return Dto(m);
  }catch{
   if(!committed){bool rolledBack=false;try{await tx.RollbackAsync(CancellationToken.None);rolledBack=true;}catch{/* Preserve exact-key journal on ambiguous commit; never delete a potentially committed file. */}if(rolledBack)try{await files.DeleteAsync(key,CancellationToken.None);}catch{/* Recovery journal remains, never report success. */}}
   throw;
  }
 }
 public async Task<UserMediaDownload> DownloadAsync(string owner,Guid id,CancellationToken ct)
 {
  var m=await db.MediaAssets.AsNoTracking().SingleOrDefaultAsync(m=>m.Id==id&&m.UploadedById==owner&&(m.AvailabilityState=="private-review"||m.AvailabilityState=="private-accessibility-report"),ct)??throw new ResourceFailure(404,"NOT_FOUND","Attachment unavailable.");
  if(m.StorageKey is null||m.ContentHash is null||m.ContentType is null||m.OriginalName is null)throw new ResourceFailure(503,"MEDIA_UNAVAILABLE","Private media metadata is incomplete.");
  var bytes=await files.ReadAsync(m.StorageKey,ct);if(bytes.LongLength!=m.Length||!SHA256.HashData(bytes).SequenceEqual(m.ContentHash))throw new ResourceFailure(503,"MEDIA_UNAVAILABLE","Private attachment integrity could not be verified.");return new(bytes,m.OriginalName,m.ContentType);
 }
}
