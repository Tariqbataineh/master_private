using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Wusool.Application.Catalog;
using Wusool.Domain.Bookings;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.AI;
namespace Wusool.Web.Controllers.Api;

/// <summary>
/// Live camera guidance for the visitor's own booking at the Orange Irbid branch, after the visit check-in
/// (the same gate as UserGuideController). The browser talks only to this controller; the Python service stays local.
/// </summary>
[Authorize(Roles="User"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OrangeGuideController(WusoolDbContext db,IOrangeGuide guide,IMemoryCache cache,IConfiguration config):ControllerBase
{
 const string Base="/api/bookings/{id:guid}/orange-guide";
 const int MaxFrame=2*1024*1024;
 public sealed record StartInput(string Destination,string Mode,string? Language=null);

 async Task<IActionResult> Gated(Guid id,Func<string,Task<IActionResult>> work,CancellationToken ct)
 {
  try
  {
   var owner=User.FindFirstValue(ClaimTypes.NameIdentifier)!;
   var b=await db.Set<Booking>().AsNoTracking().Where(x=>x.Id==id&&x.UserId==owner&&!x.IsDeleted).Select(x=>new{x.Status,x.VerifiedAt,x.BranchId,x.RequiresAssistant,x.JourneyState,x.Date,x.ScheduleBlocked}).SingleOrDefaultAsync(ct);
   if(b is null)return NotFound();
   if(!Guid.TryParse(config["OrangeGuide:BranchId"],out var branch)||b.BranchId!=branch)
    return Problem(404,"GUIDE_NOT_FOR_BRANCH","Live guidance is not available for this branch.");
   if(!GuideAccess.Open(b.Status,b.VerifiedAt,b.RequiresAssistant,b.JourneyState,b.Date,b.ScheduleBlocked))
    return b.RequiresAssistant?Problem(403,"QR_CHECKIN_REQUIRED","The guide opens after reception verifies your QR pass.")
     :Problem(403,"ARRIVAL_REQUIRED","The guide opens after you confirm your arrival on the appointment day.");
   return await work(owner+"|"+id.ToString("N"));
  }
  catch(ResourceFailure e){return Problem(e.Status,e.Code,e.Message);}
  catch(OperationCanceledException) when (ct.IsCancellationRequested){return new EmptyResult();}
 }

 static ObjectResult Problem(int status,string code,string message)=>new(new{code,message}){StatusCode=status};
 static string Key(string session)=>"orange-guide:"+session;
 bool Owns(string session,string visit)=>OrangeGuideClient.ValidSession(session)&&cache.TryGetValue(Key(session),out string? owner)&&owner==visit;

 IActionResult State(Guid id,OrangeState s)=>Ok(new{session=s.Session,status=s.Status,text=s.Text,place=s.Place,step=s.Step,total=s.Total,lastStep=s.LastStep,path=s.Path??[],reached=s.Reached,
  audio=s.Audio is null?null:$"/api/bookings/{id}/orange-guide/audio/{s.Session}/{s.SpeechId}",playAudio=s.PlayAudio});

 [HttpGet(Base+"/status")]
 public Task<IActionResult> Status(Guid id,[FromQuery]string? lang,CancellationToken ct)=>Gated(id,async _=>
 {
  var s=await guide.Status(lang,ct);
  return Ok(new{ready=s.Ready,voice=s.Voice,destinations=s.Destinations,photos=s.Photos??[],disclaimer=lang=="en"?"Experimental camera guidance. Follow the signs and staff instructions.":"إرشاد تجريبي من الكاميرا. اتبع اللافتات وتعليمات الموظفين."});
 },ct);

 [HttpGet(Base+"/photo/{place}")]
 public Task<IActionResult> Photo(Guid id,string place,CancellationToken ct)=>Gated(id,async _=>
  OrangeGuideClient.ValidPlace(place)?File(await guide.Photo(place,ct),"image/jpeg"):NotFound(),ct);

 [HttpPost(Base+"/start"),RequestSizeLimit(4096)]
 public Task<IActionResult> Start(Guid id,[FromBody]StartInput input,CancellationToken ct)=>Gated(id,async visit=>
 {
  var s=await guide.Start(input.Destination,input.Mode,input.Language,ct);
  cache.Set(Key(s.Session),visit,new MemoryCacheEntryOptions{SlidingExpiration=TimeSpan.FromMinutes(25)});
  return State(id,s);
 },ct);

 [HttpPost(Base+"/frame"),RequestSizeLimit(MaxFrame)]
 public Task<IActionResult> Frame(Guid id,CancellationToken ct)=>Gated(id,async visit=>
 {
  var session=Request.Headers["X-Guide-Session"].ToString();
  if(!Owns(session,visit))return Problem(410,"GUIDE_SESSION_EXPIRED","The guidance session ended. Start again.");
  if(Request.ContentType!="image/jpeg")return Problem(400,"PHOTO_REQUIRED","Send one JPEG frame.");
  using var ms=new MemoryStream();await Request.Body.CopyToAsync(ms,ct);
  if(ms.Length is <3 or >MaxFrame)return Problem(413,"PHOTO_TOO_LARGE","The frame is too large.");
  return State(id,await guide.Frame(session,ms.ToArray(),ct));
 },ct);

 [HttpGet(Base+"/audio/{session}/{speechId:int}")]
 public Task<IActionResult> Audio(Guid id,string session,int speechId,CancellationToken ct)=>Gated(id,async visit=>
  Owns(session,visit)?File(await guide.Audio(session,speechId,ct),"audio/wav"):NotFound(),ct);
}
