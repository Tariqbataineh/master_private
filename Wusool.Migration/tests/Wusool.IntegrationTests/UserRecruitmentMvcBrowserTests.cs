using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Schema.Recruitment;
using Wusool.Infrastructure.Persistence;
namespace Wusool.IntegrationTests;
[Collection("User Portal browser resources")]
public sealed class UserRecruitmentMvcBrowserTests
{
 [Fact] public async Task OriginalExamInterviewOfferControls_PersistThroughMvc_EnglishAndArabic()
 {
  using var f=new ProfileSqliteFixture(browser:true,hostingPort:7296,accounts:true);var ids=await UserPortalSqlIntegrationTests.Catalog(f);
  var accounts=new[]{await f.Account(),await f.Account()};var rows=new List<object>();var examIds=new List<Guid>();var offerIds=new List<Guid>();var interviewIds=new List<Guid>();
  using(var scope=f.Factory.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var vacancy=new JobVacancy{OrganizationId=ids.org,BranchId=ids.branch,Title="TEST-only recruitment controls",Qualifications="TEST-only",Positions=2,State="published",ClosingDate=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7))};db.Add(vacancy);
   foreach(var account in accounts){var app=new JobApplication{VacancyId=vacancy.Id,OrganizationId=ids.org,UserId=account.Id,Decision="proceed-to-offer",ConsentConfirmedAt=DateTimeOffset.UtcNow};var exam=new RecruitmentExam{ApplicationId=app.Id,Title="TEST-only authored exam",StartsAt=DateTimeOffset.UtcNow.AddMinutes(-1),DeadlineAt=DateTimeOffset.UtcNow.AddHours(1),DurationMinutes=30,MaxScore=100,PassScore=50,State="sent"};var q=new ExamQuestion{ExamId=exam.Id,Kind="single-choice",Text="TEST-only choice",Points=100};var interview=new JobInterview{ApplicationId=app.Id,OrganizationId=ids.org,UserId=account.Id,BranchId=ids.branch,Round=1,Mode="online",State="invited",Confirmation="pending",StartsAt=DateTimeOffset.UtcNow.AddDays(2),EndsAt=DateTimeOffset.UtcNow.AddDays(2).AddMinutes(30),Location="TEST-only no real meeting provider"};var offer=new JobOffer{ApplicationId=app.Id,Terms="TEST-only terms",State="issued",EmploymentStatus="not-started"};db.AddRange(app,exam,q,new ExamOption{QuestionId=q.Id,Text="TEST-only choice A",IsCorrect=true},interview,offer);rows.Add(new{account.Email,account.Password,examId=exam.Id,interviewId=interview.Id,offerId=offer.Id});examIds.Add(exam.Id);offerIds.Add(offer.Id);interviewIds.Add(interview.Id);}await db.SaveChangesAsync();
  }
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;
  var start=new ProcessStartInfo("node"){WorkingDirectory=root!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/user-razor-mvc/recruitment-browser.cjs");start.Environment["NODE_USE_SYSTEM_CA"]="1";using var process=Process.Start(start)!;await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(rows));process.StandardInput.Close();var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));try{await process.WaitForExitAsync(timeout.Token);}finally{if(!process.HasExited)process.Kill(true);}_=await output;_=await error;Assert.True(process.ExitCode==0,"See recruitment-browser-results.json; no successful requests mocked, no SQL Server access.");
  using var verify=f.Factory.Services.CreateScope();var database=verify.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(2,await database.RecruitmentExams.CountAsync(e=>examIds.Contains(e.Id)&&e.State=="under-review"&&e.SubmittedAt!=null));Assert.Equal(2,await database.JobInterviews.CountAsync(i=>interviewIds.Contains(i.Id)&&i.Confirmation=="confirmed"));Assert.Equal(2,await database.JobOffers.CountAsync(o=>offerIds.Contains(o.Id)&&o.State=="accepted"&&o.EmploymentStatus=="awaiting-start"));
 }
}
