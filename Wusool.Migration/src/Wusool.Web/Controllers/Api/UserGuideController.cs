using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Bookings;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Catalog;
using Wusool.Domain.Schema.Profiles;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.AI;
namespace Wusool.Web.Controllers.Api;

/// <summary>
/// An assisted visit opens the guide after reception verified the QR pass. A visit without assistance has no reception
/// step: it opens once the visitor reports arrival on the appointment day.
/// </summary>
internal static class GuideAccess
{
 public static bool Open(string status,DateTimeOffset? verifiedAt,bool assisted,string journey,DateOnly date,bool blocked)=>
  verifiedAt!=null&&status is "confirmed" or "in-progress"
  ||!assisted&&!blocked&&status=="confirmed"&&journey=="arrived"
   &&date==DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow,"Asia/Amman").DateTime);
}

/// <summary>
/// AI indoor guide for the visitor's own booking, available after the check-in described in GuideAccess.
/// One photo in, a short JSON guidance answer out. Photos are processed in memory and never stored.
/// </summary>
[Authorize(Roles="User"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserGuideController(WusoolDbContext db,IWusoolGuide guide,TicketGuideMemory memory,IConfiguration config):ControllerBase
{
 static ObjectResult Problem(int status,string code,string message)=>new(new{code,message}){StatusCode=status};

 [HttpGet("/api/bookings/{id:guid}/ai-guide/status")]
 public async Task<IActionResult> Status(Guid id,CancellationToken ct)
 {
  var owner=User.FindFirstValue(ClaimTypes.NameIdentifier)!;
  var b=await db.Set<Booking>().AsNoTracking().Where(x=>x.Id==id&&x.UserId==owner&&!x.IsDeleted).Select(x=>new{x.Status,x.VerifiedAt,x.RequiresAssistant,x.JourneyState,x.Date,x.ScheduleBlocked}).SingleOrDefaultAsync(ct);
  if(b is null)return NotFound();
  return Ok(new{available=GuideAccess.Open(b.Status,b.VerifiedAt,b.RequiresAssistant,b.JourneyState,b.Date,b.ScheduleBlocked),verifiedAt=b.VerifiedAt,status=b.Status,needsQr=b.RequiresAssistant});
 }

 [HttpPost("/api/bookings/{id:guid}/ai-guide"),RequestSizeLimit(9*1024*1024)]
 [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("ai-vision")]
 public async Task<IActionResult> Guide(Guid id,[FromQuery]string? lang,CancellationToken ct)
 {
  try
  {
   var owner=User.FindFirstValue(ClaimTypes.NameIdentifier)!;
   var b=await db.Set<Booking>().AsNoTracking().Where(x=>x.Id==id&&x.UserId==owner&&!x.IsDeleted)
    .Select(x=>new{x.Status,x.VerifiedAt,x.BranchId,x.ServiceId,x.RequiresAssistant,x.Purpose,x.JourneyState,x.Date,x.ScheduleBlocked,x.ArrivedAt}).SingleOrDefaultAsync(ct);
   if(b is null)return NotFound();
   if(!GuideAccess.Open(b.Status,b.VerifiedAt,b.RequiresAssistant,b.JourneyState,b.Date,b.ScheduleBlocked))
    return b.RequiresAssistant?Problem(403,"QR_CHECKIN_REQUIRED","The AI guide opens after reception verifies your QR pass.")
     :Problem(403,"ARRIVAL_REQUIRED","The AI guide opens after you confirm your arrival on the appointment day.");
   if(!Request.HasFormContentType)return Problem(400,"PHOTO_REQUIRED","Send one photo.");
   var form=await Request.ReadFormAsync(ct);
   if(form.Files.Count!=1||form.Files[0].Name!="file")return Problem(400,"PHOTO_REQUIRED","Send exactly one photo.");
   var file=form.Files[0];if(file.Length is <1 or >8*1024*1024)return Problem(413,"PHOTO_TOO_LARGE","The photo must be smaller than 8 MB.");
   using var ms=new MemoryStream();await file.CopyToAsync(ms,ct);var bytes=ms.ToArray();
   VisionImages.Validate(file.FileName,file.ContentType,bytes);
   var capturedAt=DateTimeOffset.UtcNow;
   var imageHash=Convert.ToHexString(SHA256.HashData(bytes));
   var language=lang=="ar"?"ar":"en";
   var visit=new TicketGuideMemory.Visit(owner,id,b.VerifiedAt??b.ArrivedAt??default);
   var previous=memory.Read(visit,imageHash,language);

   var branch=await db.Set<Branch>().AsNoTracking().Where(x=>x.Id==b.BranchId).Select(x=>new{x.Name,x.Address,x.City,Org=x.Organization.Name}).SingleAsync(ct);
   var branchEn=await db.BranchTranslations.AsNoTracking().Where(t=>t.BranchId==b.BranchId&&t.Language=="en").Select(t=>t.Name).FirstOrDefaultAsync(ct);
   var service=await db.Set<TicketService>().AsNoTracking().Where(s=>s.Id==b.ServiceId).Select(s=>s.Name).FirstOrDefaultAsync(ct);
   var serviceEn=await db.TicketServiceTranslations.AsNoTracking().Where(t=>t.TicketServiceId==b.ServiceId&&t.Language=="en").Select(t=>t.Name).FirstOrDefaultAsync(ct);
   var facilities=await db.Set<BranchFacility>().AsNoTracking().Where(f=>f.BranchId==b.BranchId&&f.VerifiedAt!=null)
    .Select(f=>new{Code=db.Set<AccessibilityFeature>().Where(a=>a.Id==f.FeatureId).Select(a=>a.Code).FirstOrDefault(),f.Available}).ToListAsync(ct);
   var guidance=await db.Set<UserPreferences>().AsNoTracking().Where(p=>p.UserId==owner).Select(p=>p.GuidanceMethod).FirstOrDefaultAsync(ct);
   var profile = Guid.TryParse(config["OrangeGuide:BranchId"], out var orange) && b.BranchId == orange
    ? "orange-irbid" : "unavailable";
   var context=string.Join("\n",new[]{
    $"Navigation profile: {profile}",
    $"Organization: {branch.Org}",
    $"Branch: {branch.Name}{(branchEn is null?"":" ("+branchEn+")")} — {branch.Address}, {branch.City}",
    $"Booked service (destination): {service}{(serviceEn is null?"":" ("+serviceEn+")")}",
    $"Visitor booked staff assistance: {(b.RequiresAssistant?"yes":"no")}",
    $"Visitor's preferred guidance: {guidance??"not set"}",
    facilities.Count==0?"Verified branch accessibility facilities: none recorded":
     "Verified branch accessibility facilities: "+string.Join(", ",facilities.Select(f=>$"{f.Code}={(f.Available==true?"available":f.Available==false?"not available":"unknown")}"))});
   if(previous is not null)
    context+="\nPrevious camera observation (unverified; continuity only): "+System.Text.Json.JsonSerializer.Serialize(previous.Description);
   var result=await guide.Guide(bytes,context,language,ct);
   if((result.Confidence is "medium" or "high")&&!result.AskStaff&&!b.RequiresAssistant)
    memory.Remember(visit,new(result.WhereYouAre[..Math.Min(result.WhereYouAre.Length,400)],imageHash,capturedAt,language));
   return Ok(new{result.WhereYouAre,result.Steps,result.Accessibility,result.Hazards,result.Confidence,askStaff=result.AskStaff||b.RequiresAssistant,
    hasPreviousObservation=previous is not null,
    destination=new{branch=lang=="ar"?branch.Name:branchEn??branch.Name,service=lang=="ar"?service:serviceEn??service},
    disclaimer=lang=="ar"?"اقتراح من الذكاء الاصطناعي حسب الصورة. اتبع اللافتات وتعليمات الموظفين.":"AI suggestion from your photo. Follow signs and staff instructions."});
  }
  catch(ResourceFailure e){return Problem(e.Status,e.Code,e.Message);}
 }
}
