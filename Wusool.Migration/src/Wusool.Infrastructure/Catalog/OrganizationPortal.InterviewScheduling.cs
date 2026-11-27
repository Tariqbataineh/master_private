using System.Data;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Bookings;
using Wusool.Domain.Schema.Recruitment;

namespace Wusool.Infrastructure.Catalog;
public sealed partial class OrganizationPortal
{
 public async Task<object> InterviewOptionsAsync(string owner,Guid application,CancellationToken ct)
 {
  var c=await RecruitContext(owner,ct);var app=await ScopedApplications(c).AsNoTracking().Where(a=>a.Id==application).Select(a=>new{a.UserId}).SingleOrDefaultAsync(ct)??throw Missing();var now=DateTimeOffset.UtcNow;
  return new{items=await db.Set<Booking>().AsNoTracking().Where(b=>b.OrganizationId==c.OrganizationId&&b.UserId==app.UserId&&!b.IsDeleted&&b.Status=="confirmed"&&b.StartsAt>now&&!b.ScheduleBlocked&&!b.ScheduleConflict&&b.DurationMinutes>=30&&Branches(c).Any(s=>s.Id==b.BranchId&&s.Active&&s.IsPublished)).OrderBy(b=>b.StartsAt).Take(100).Select(b=>new{b.Id,b.Version,b.Reference,b.BranchId,b.BranchName,b.Date,b.Time,b.StartsAt,b.EndsAt,b.RequiresAssistant}).ToListAsync(ct)};
 }
 public async Task<object> ScheduleInterviewAsync(string owner,Guid application,Guid? interview,Guid expected,InterviewScheduleInput input,CancellationToken ct)
 {
  var c=await RecruitContext(owner,ct);
  var online=input.Mode=="online";
  if(!online&&(input.BookingId is null||input.BookingVersion is null))throw Invalid("Choose a confirmed linked appointment for an in-person interview.");
  if(input.Mode is not ("online" or "in-person")||input.StartAt<=DateTimeOffset.UtcNow||input.StartAt.Ticks%TimeSpan.TicksPerMinute!=0||(!online&&(string.IsNullOrWhiteSpace(input.Location)||input.Location.Length>2000))||string.IsNullOrWhiteSpace(input.InterviewerName)||input.InterviewerName.Length>200||input.CandidateMessage.Length>10000)throw Invalid("Choose a future minute-aligned interview, interviewer, branch and location.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var app=await ScopedApplications(c).SingleOrDefaultAsync(a=>a.Id==application,ct)??throw Missing();if(app.Decision!="pending")throw new ResourceFailure(409,"INVALID_STATE","Only pending applications can be invited.");
  var old=interview is Guid id?await db.JobInterviews.SingleOrDefaultAsync(i=>i.Id==id&&i.ApplicationId==application&&i.OrganizationId==c.OrganizationId,ct)??throw Missing():null;
  if(old!=null&&!c.AllBranches&&(old.BranchId==null||!c.BranchIds.Contains(old.BranchId.Value)))throw Missing();
  if((old?.Version??app.Version)!=expected)throw new ResourceFailure(412,"CONFLICT","Application/interview changed.");
  if(old is not null&&old.State is not("invited" or "confirmed" or "declined"))throw new ResourceFailure(409,"INVALID_STATE","This interview cannot be rescheduled.");
  var exam=await db.RecruitmentExams.Where(e=>e.ApplicationId==application).OrderByDescending(e=>e.CreatedAt).ThenBy(e=>e.Id).FirstOrDefaultAsync(ct);
  if(exam is null||exam.State!="reviewed"||exam.ReviewedAt==null||exam.Score==null||exam.Score<exam.PassScore)throw new ResourceFailure(409,"EXAM_REQUIRED","The latest assessment must have a reviewed passing score.");
  if(old is null&&await db.JobInterviews.AnyAsync(i=>i.ApplicationId==application&&(i.State=="invited"||i.State=="confirmed"),ct))throw new ResourceFailure(409,"ACTIVE_INTERVIEW","Finish or cancel the active interview first.");
  var end=input.StartAt.AddMinutes(30);
  var booking=online?null:(await db.Set<Booking>().SingleOrDefaultAsync(b=>b.Id==input.BookingId&&b.OrganizationId==c.OrganizationId&&b.UserId==app.UserId&&!b.IsDeleted,ct)??throw Missing());
  var branchId=online?await Vacancies(c).Where(v=>v.Id==app.VacancyId).Select(v=>v.BranchId).SingleAsync(ct):booking!.BranchId;
  var branch=branchId is Guid key?await Branches(c).Where(b=>b.Id==key&&(online||b.Active&&b.IsPublished)).Select(b=>new{b.Id,b.Name,b.City,b.Address}).SingleOrDefaultAsync(ct):null;
  if(!c.AllBranches&&branch is null)throw Missing();
  if(booking is not null){
   if(booking.Version!=input.BookingVersion)throw new ResourceFailure(412,"CONFLICT","Linked appointment changed.");
   if(branch==null||input.BranchId!=branch.Id||booking.Status!="confirmed"||booking.StartsAt!=input.StartAt||booking.EndsAt<end||booking.ScheduleBlocked||booking.ScheduleConflict||input.RequiresAssistant&&!booking.RequiresAssistant)throw new ResourceFailure(409,"LINKED_VISIT_REQUIRED","A current confirmed appointment must cover this branch, time, candidate and assistance requirement.");
  }
  var bookingId=booking?.Id;
  if(old?.BookingId is Guid prior&&prior!=bookingId)throw new ResourceFailure(409,"LINKED_VISIT_REQUIRED","Resolve the old linked appointment before changing it; it is never silently cancelled.");
  if(await db.JobInterviews.AnyAsync(i=>i.Id!=(old==null?Guid.Empty:old.Id)&&(i.State=="invited"||i.State=="confirmed")&&((i.UserId==app.UserId||i.InterviewerId==owner)&&i.StartsAt<end&&i.EndsAt>input.StartAt||bookingId.HasValue&&i.BookingId==bookingId),ct))throw new ResourceFailure(409,"INTERVIEW_OVERLAP","Candidate, interviewer or linked appointment is already reserved.");
  var row=old??new JobInterview{ApplicationId=application,OrganizationId=c.OrganizationId,UserId=app.UserId,Round=1+(await db.JobInterviews.Where(i=>i.ApplicationId==application).Select(i=>(int?)i.Round).MaxAsync(ct)??0)};
  if(old==null)db.Add(row);row.InterviewerId=owner;row.InterviewerNameSnapshot=input.InterviewerName.Trim();row.StartsAt=input.StartAt;row.EndsAt=end;row.Mode=input.Mode;row.BranchId=branch?.Id;row.BookingId=bookingId;row.BranchNameSnapshot=branch?.Name;row.BranchAddressSnapshot=branch?.Address;row.BranchCitySnapshot=branch?.City;row.Location=online?"https://localhost:8443/wusool-"+Guid.NewGuid().ToString("N"):input.Location.Trim();row.CandidateMessage=input.CandidateMessage.Trim();row.RequiresAssistant=input.RequiresAssistant;row.State="invited";row.Confirmation="pending";
  exam.RevealScore=true;exam.PublishedAt??=DateTimeOffset.UtcNow;app.Version=Guid.NewGuid();db.InterviewEvents.Add(new(){InterviewId=row.Id,ActorId=owner,Action=old==null?"invited":"rescheduled",CandidateMessage=row.CandidateMessage});Event(owner,app,old==null?"Interview invitation":"Interview updated — confirmation required");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{row.Id,revision=row.Version,status=row.State,bookingId};
 }
}
