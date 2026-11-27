using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Domain.Schema.Recruitment;
using Wusool.Infrastructure.Profiles;
namespace Wusool.Infrastructure.Catalog;
public sealed partial class OrganizationPortal
{
 public async Task<CvUpload> ApplicationCvAsync(string owner,Guid application,CancellationToken ct)
 {
  var context=await RecruitContext(owner,ct);var snapshot=await ScopedApplications(context).AsNoTracking().Where(a=>a.Id==application&&a.ConsentConfirmedAt!=null).Join(db.Set<ApplicationProfileSnapshot>().AsNoTracking(),a=>a.Id,p=>p.ApplicationId,(a,p)=>new{a.UserId,p.CvVersionReference,p.CvContentHash}).SingleOrDefaultAsync(ct)??throw Missing();
  if(!Guid.TryParse(snapshot.CvVersionReference,out var id)||snapshot.CvContentHash is not {Length:32})throw new ResourceFailure(404,"NO_CONSENTED_CV","No verified uploaded CV reference was shared.");
  var document=await db.UserCvDocuments.AsNoTracking().Where(d=>d.Id==id&&d.UserId==snapshot.UserId&&!d.DeletionPending).Select(d=>new{d.StorageKey,d.OriginalName,d.MediaType,d.Size,d.Sha256}).SingleOrDefaultAsync(ct);
  if(document==null||!CryptographicOperations.FixedTimeEquals(snapshot.CvContentHash,document.Sha256))throw new ResourceFailure(410,"CV_UNAVAILABLE","The exact consented CV version is no longer available; a newer private profile CV is never substituted.");
  byte[] bytes;try{bytes=await files.ReadAsync(document.StorageKey,ct);}catch(FileNotFoundException){throw new ResourceFailure(410,"CV_UNAVAILABLE","Consented CV bytes are no longer available.");}
  if(bytes.LongLength!=document.Size||!CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes),snapshot.CvContentHash))throw new ResourceFailure(503,"CORRUPT_MEDIA","CV integrity verification failed.");var result=new CvUpload(document.OriginalName,document.MediaType,bytes);try{CvContent.Validate(result);}catch(ProfileFailure e){throw new ResourceFailure(e.Status,e.Code,e.Message);}return result;
 }
}
