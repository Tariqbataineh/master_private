using System.Data;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Recruitment;

namespace Wusool.Infrastructure.Catalog;
public sealed partial class UserPortal
{
 public async Task<object> RecruitmentRecordsAsync(string owner,string kind,CancellationToken ct)
 {
  var owned=db.JobApplications.AsNoTracking().Where(a=>a.UserId==owner).Select(a=>a.Id);
  if(kind=="interviews"){var now=DateTimeOffset.UtcNow;var entryCutoff=now.AddMinutes(30);return new{items=await db.JobInterviews.AsNoTracking().Where(i=>owned.Contains(i.ApplicationId)).OrderBy(i=>i.StartsAt).Select(i=>new{i.Id,i.ApplicationId,i.Round,i.BookingId,startAt=i.StartsAt,endAt=i.EndsAt,i.Mode,i.BranchId,location=i.Mode=="online"?null:i.Location,meeting=new{linkAvailable=i.Mode=="online"&&i.Location!=null&&i.Location.StartsWith("https://localhost:8443/wusool-"),localJoinUrl=i.Mode=="online"&&i.Location!=null&&i.Location.StartsWith("https://localhost:8443/wusool-")&&i.State=="confirmed"&&i.Confirmation=="confirmed"&&i.StartsAt<=entryCutoff&&i.EndsAt>now?i.Location:null},status=i.State,i.Confirmation,i.CandidateMessage,i.Outcome,i.CompletedAt,revision=i.Version,version=i.Version}).ToListAsync(ct)};}
  if(kind=="offers")return new{items=await db.JobOffers.AsNoTracking().Where(o=>owned.Contains(o.ApplicationId)).OrderByDescending(o=>o.CreatedAt).Select(o=>new{o.Id,o.ApplicationId,o.Terms,status=o.State,o.EmploymentStatus,o.StartedAt,o.CreatedAt,revision=o.Version,version=o.Version}).ToListAsync(ct)};
  if(kind=="exams")
  {
   // Four explicit projections avoid collection cartesian products and N+1 queries.
   // One serializable read transaction keeps exam state, questions and saved answers coherent.
   await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
   var rows=await db.RecruitmentExams.AsNoTracking().Where(e=>owned.Contains(e.ApplicationId)).OrderByDescending(e=>e.CreatedAt).Select(e=>new{e.Id,e.ApplicationId,e.Title,startAt=e.StartsAt,e.DeadlineAt,e.DurationMinutes,e.MaxScore,e.PassScore,status=e.State,score=e.RevealScore?e.Score:null,e.RevealScore,e.StartedAt,e.SubmittedAt,e.CreatedAt,revision=e.Version,version=e.Version}).ToListAsync(ct);
   var ids=rows.Where(e=>e.status!="sent").Select(e=>e.Id).ToArray();
   var questions=await db.ExamQuestions.AsNoTracking().Where(q=>ids.Contains(q.ExamId)).OrderBy(q=>q.Position).Select(q=>new{q.Id,q.ExamId,type=q.Kind,text=q.Text,q.Points}).ToListAsync(ct);var questionIds=questions.Select(q=>q.Id).ToArray();
   var options=await db.ExamOptions.AsNoTracking().Where(o=>questionIds.Contains(o.QuestionId)).OrderBy(o=>o.Position).Select(o=>new{o.Id,o.QuestionId,text=o.Text}).ToListAsync(ct);
   var answers=await db.ExamAnswers.AsNoTracking().Where(a=>questionIds.Contains(a.QuestionId)).Select(a=>new{a.QuestionId,a.OptionId}).ToListAsync(ct);var byExam=questions.ToLookup(q=>q.ExamId);var byQuestion=options.ToLookup(o=>o.QuestionId);var saved=answers.ToDictionary(a=>a.QuestionId);
   await tx.CommitAsync(ct);return new{items=rows.Select(e=>new{e.Id,e.ApplicationId,e.Title,e.startAt,e.DeadlineAt,e.DurationMinutes,e.MaxScore,e.PassScore,e.status,e.score,e.RevealScore,e.StartedAt,e.SubmittedAt,e.CreatedAt,e.revision,e.version,savedAnswers=byExam[e.Id].Where(q=>saved.ContainsKey(q.Id)).Select(q=>new{questionId=q.Id,optionId=saved[q.Id]}).ToArray(),questions=byExam[e.Id].Select(q=>new{q.Id,q.type,q.text,q.Points,options=byQuestion[q.Id].Select(o=>new{o.Id,o.text}).ToArray()}).ToArray()}).ToArray()};
  }
  throw Invalid("Unsupported recruitment resource.");
 }
 public async Task<object> RecruitmentActionAsync(string owner,string kind,Guid id,Guid expected,string action,IReadOnlyList<JobAnswerInput>? answers,CancellationToken ct)
 {
  var owned=db.JobApplications.Where(a=>a.UserId==owner&&a.Decision!="accepted"&&a.Decision!="rejected").Select(a=>a.Id);
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  if(kind=="offers")
  {
   var offer=await db.JobOffers.SingleOrDefaultAsync(o=>o.Id==id&&db.JobApplications.Any(a=>a.Id==o.ApplicationId&&a.UserId==owner),ct)??throw Missing();
   if(offer.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Offer changed.");if(offer.State!="issued"||action is not("accepted" or "declined"))throw new ResourceFailure(409,"INVALID_STATE","Offer cannot accept this response.");
   var application=await db.JobApplications.SingleAsync(a=>a.Id==offer.ApplicationId&&a.UserId==owner,ct);if(application.Decision!="proceed-to-offer")throw new ResourceFailure(409,"INVALID_STATE","The application is not awaiting an offer response.");application.Decision=action=="accepted"?"accepted":"rejected";application.AcceptedAt=action=="accepted"?DateTimeOffset.UtcNow:null;application.RejectedAt=action=="declined"?DateTimeOffset.UtcNow:null;application.EmploymentStatus=action=="accepted"?"awaiting-start":"not-started";if(action=="declined")application.EmploymentStartAt=null;application.Version=Guid.NewGuid();offer.State=action;offer.EmploymentStatus=action=="accepted"?"awaiting-start":"not-started";offer.RespondedAt=DateTimeOffset.UtcNow;db.JobOfferEvents.Add(new(){OfferId=id,ActorId=owner,Action=action});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{offer.Id,offer.Version,status=offer.State};
  }
  if(kind=="interviews")
  {
   var i=await db.JobInterviews.SingleOrDefaultAsync(i=>i.Id==id&&owned.Contains(i.ApplicationId),ct)??throw Missing();if(i.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Interview changed.");
   if(i.StartsAt<=DateTimeOffset.UtcNow||!(i.State=="invited"||i.State=="confirmed"&&action=="declined")||action is not("confirmed" or "declined"))throw new ResourceFailure(409,"INVALID_STATE","Invitation is no longer available.");
   if(i.Mode=="in-person"){
    if(action=="confirmed"&&i.BookingId==null)throw new ResourceFailure(409,"LINKED_VISIT_REQUIRED","The organization must configure a real linked appointment/service; no generic booking is fabricated.");
    if(i.BookingId is Guid linkedId){
     var linked=await db.Set<Wusool.Domain.Bookings.Booking>().AsNoTracking().Where(b=>b.Id==linkedId&&b.UserId==owner&&b.OrganizationId==i.OrganizationId&&b.BranchId==i.BranchId&&!b.IsDeleted).Select(b=>new{b.Id,b.Status,b.StartsAt,b.EndsAt,b.ScheduleBlocked,b.ScheduleConflict,b.Version,b.Revision}).SingleOrDefaultAsync(ct)??throw new ResourceFailure(409,"INVALID_LINKED_VISIT","The linked appointment must belong to this candidate and branch.");
     if(action=="confirmed"&&(linked.Status is not("pending" or "confirmed")||linked.StartsAt!=i.StartsAt||linked.EndsAt<i.EndsAt||linked.ScheduleBlocked||linked.ScheduleConflict))throw new ResourceFailure(409,"INVALID_LINKED_VISIT","The real linked appointment no longer covers this interview. Confirmation does not approve a pending visit.");
     if(action=="declined"&&linked.Status!="cancelled"){
      if(bookingWorkflow==null)throw new ResourceFailure(503,"BOOKING_WORKFLOW_UNAVAILABLE","Linked cancellation unavailable.");
      await bookingWorkflow.ChangeAsync(new(owner,"User"),linked.Id,linked.Version,new("cancel","Associated interview declined by candidate",linked.Revision,"Asia/Amman"),ct);
     }
    }
   }
   if(action=="confirmed"&&await db.JobInterviews.AnyAsync(x=>x.Id!=id&&x.UserId==owner&&(x.State=="confirmed"||x.State=="invited")&&x.StartsAt<i.EndsAt&&x.EndsAt>i.StartsAt,ct))throw new ResourceFailure(409,"INTERVIEW_OVERLAP","Another interview overlaps.");
   i.State=action;i.Confirmation=action;db.InterviewEvents.Add(new(){InterviewId=id,ActorId=owner,Action=action});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{i.Id,i.Version,status=i.State};
  }
  if(kind!="exams")throw Invalid("Unsupported action resource.");
  var e=await db.RecruitmentExams.SingleOrDefaultAsync(e=>e.Id==id&&owned.Contains(e.ApplicationId),ct)??throw Missing();if(e.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Exam changed.");
  var now=DateTimeOffset.UtcNow;var end=e.StartedAt is null?e.DeadlineAt:new[]{e.DeadlineAt,e.StartedAt.Value.AddMinutes(e.DurationMinutes)}.Min();
  if(action=="start")
  {if(e.State!="sent"||now<e.StartsAt||now>=end)throw new ResourceFailure(409,"EXAM_CLOSED","Exam cannot be started now.");e.State="in-progress";e.StartedAt=now;}
  else if(action is "save" or "submit")
  {
   if(e.State!="in-progress"||e.SubmittedAt!=null)throw new ResourceFailure(409,"INVALID_STATE","Exam is not in progress.");
   var expired=now>=end;if(action=="save"&&expired||expired&&answers?.Count>0)throw new ResourceFailure(409,"EXAM_EXPIRED","New answers cannot be saved after expiry.");
   var questions=await db.ExamQuestions.Where(q=>q.ExamId==e.Id).Select(q=>new{q.Id,q.Points}).ToListAsync(ct);
   var options=await db.ExamOptions.AsNoTracking().Where(o=>db.ExamQuestions.Any(q=>q.ExamId==e.Id&&q.Id==o.QuestionId)).Select(o=>new{o.Id,o.QuestionId,o.IsCorrect}).ToListAsync(ct);
   if(answers?.Count>50||answers?.Select(a=>a.QuestionId).Distinct().Count()!=answers?.Count)throw Invalid("Invalid answer collection.");
   var saved=await db.ExamAnswers.Where(a=>db.ExamQuestions.Any(q=>q.ExamId==e.Id&&q.Id==a.QuestionId)).ToListAsync(ct);
   if(answers is not null&&!expired)foreach(var answer in answers)
   {
    if(!questions.Any(q=>q.Id==answer.QuestionId)||!Guid.TryParse(answer.Answer,out var option)||!options.Any(o=>o.Id==option&&o.QuestionId==answer.QuestionId))throw Invalid("Invalid exam option.");
    var row=saved.SingleOrDefault(x=>x.QuestionId==answer.QuestionId);if(row is null){row=new(){QuestionId=answer.QuestionId};saved.Add(row);db.ExamAnswers.Add(row);}row.OptionId=option;row.SavedAt=now;
   }
   if(action=="submit")
   {var total=questions.Sum(q=>q.Points);if(total<=0)throw new ResourceFailure(409,"EXAM_NOT_CONFIGURED","Exam has no scored questions.");var earned=questions.Where(q=>saved.Any(a=>a.QuestionId==q.Id&&options.Any(o=>o.Id==a.OptionId&&o.IsCorrect))).Sum(q=>q.Points);e.Score=Math.Round(earned/total*e.MaxScore);e.State="under-review";e.SubmittedAt=now;e.TimedOut=expired;foreach(var answer in saved)answer.SubmittedAt=now;}
  }
  else throw Invalid("Unsupported exam action.");
  // Answer-only saves must rotate the exam ETag too; otherwise a stale tab can overwrite newer answers.
  e.Version=Guid.NewGuid();
  db.ExamEvents.Add(new(){ExamId=id,ActorId=owner,Action=action});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{e.Id,e.Version,status=e.State};
 }
}
