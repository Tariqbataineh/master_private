using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Recruitment;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;

public sealed class FrontendWorkflowCompletionTests
{
 internal static async Task<(Guid Exam,Guid Question,Guid A,Guid B)> Exam(ProfileSqliteFixture f,TestAccount user)
 {
  var ids=await UserPortalSqlIntegrationTests.Catalog(f);using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var vacancy=new JobVacancy{OrganizationId=ids.org,BranchId=ids.branch,Title="Isolated authored exam workflow",Qualifications="Test only",Positions=1,State="published",ClosingDate=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7))};var app=new JobApplication{VacancyId=vacancy.Id,OrganizationId=ids.org,UserId=user.Id,Decision="pending",ConsentConfirmedAt=DateTimeOffset.UtcNow};var exam=new RecruitmentExam{ApplicationId=app.Id,Title="Isolated exam concurrency",StartsAt=DateTimeOffset.UtcNow.AddMinutes(-1),DeadlineAt=DateTimeOffset.UtcNow.AddHours(1),DurationMinutes=30,MaxScore=100,PassScore=50,State="sent"};var question=new ExamQuestion{ExamId=exam.Id,Kind="multiple-choice",Text="Isolated authored question",Points=100};var a=new ExamOption{QuestionId=question.Id,Text="Option A",Position=0,IsCorrect=true};var b=new ExamOption{QuestionId=question.Id,Text="Option B",Position=1,IsCorrect=false};db.AddRange(vacancy,app,exam,question,a,b);await db.SaveChangesAsync();return(exam.Id,question.Id,a.Id,b.Id);
 }
 [Fact] public async Task AnswerOnlySaves_RotateEtags_RejectStaleAndForeignWrites_AndSubmitSavedAnswers()
 {
  using var f=new ProfileSqliteFixture(accounts:true);var user=await f.Account();var stranger=await f.Account();var ids=await Exam(f,user);using var c=f.Client();await LoginAsync(c,user);await RefreshCsrfAsync(c);Guid version;
  using(var scope=f.Factory.Services.CreateScope())version=await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().RecruitmentExams.Where(e=>e.Id==ids.Exam).Select(e=>e.Version).SingleAsync();var path="/user/actions/recruitment/exams/"+ids.Exam+"/actions";
  async Task<JsonElement> Action(string action,Guid expected,Guid? option=null){var response=await AdminProviderIndependentTests.Send(c,HttpMethod.Post,path,new{action,answers=option==null?null:new[]{new{questionId=ids.Question,answer=option.ToString()}}},expected);Assert.Equal(HttpStatusCode.OK,response.StatusCode);return await response.Content.ReadFromJsonAsync<JsonElement>();}
  var started=(await Action("start",version)).GetProperty("version").GetGuid();var saved=(await Action("save",started,ids.A)).GetProperty("version").GetGuid();Assert.NotEqual(started,saved);
  var stale=await AdminProviderIndependentTests.Send(c,HttpMethod.Post,path,new{action="save",answers=new[]{new{questionId=ids.Question,answer=ids.B.ToString()}}},started);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);
  using(var scope=f.Factory.Services.CreateScope())Assert.Equal(ids.A,(await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().ExamAnswers.AsNoTracking().SingleAsync()).OptionId);
  using var other=f.Client();await LoginAsync(other,stranger);await RefreshCsrfAsync(other);Assert.Equal(HttpStatusCode.NotFound,(await AdminProviderIndependentTests.Send(other,HttpMethod.Post,path,new{action="save",answers=new[]{new{questionId=ids.Question,answer=ids.B.ToString()}}},saved)).StatusCode);
  var second=(await Action("save",saved,ids.B)).GetProperty("version").GetGuid();Assert.NotEqual(saved,second);await Action("submit",second);
  using var verify=f.Factory.Services.CreateScope();var db=verify.ServiceProvider.GetRequiredService<WusoolDbContext>();var exam=await db.RecruitmentExams.AsNoTracking().SingleAsync();Assert.Equal("under-review",exam.State);Assert.Equal(0m,exam.Score);Assert.Equal(2,await db.ExamEvents.CountAsync(e=>e.Action=="save"));Assert.False(exam.RevealScore);
 }
 [Fact] public async Task ActualExamAndOrganizationPreferenceControls_SaveReloadAndSerializePendingActions()
 {
  using var f=new ProfileSqliteFixture(hostingPort:7312,accounts:true);var user=await f.Account();var ids=await Exam(f,user);var representative=await f.Account("Organization");var org=await UserPortalSqlIntegrationTests.Catalog(f);Guid membership;
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var organization=await db.Set<Organization>().SingleAsync(o=>o.Id==org.org);organization.RepresentativeUserId=representative.Id;var member=new OrganizationMembership{Id=Guid.NewGuid(),OrganizationId=org.org,UserId=representative.Id,MembershipRole="owner",AllBranches=true,Active=true,Version=Guid.NewGuid()};membership=member.Id;db.Add(member);await db.SaveChangesAsync();}
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;var start=new ProcessStartInfo("node"){WorkingDirectory=root!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/frontend-workflow-completion/browser.cjs");using var p=Process.Start(start)!;await p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{user=new{email=user.Email,password=user.Password},organization=new{email=representative.Email,password=representative.Password},examId=ids.Exam}));p.StandardInput.Close();var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(120));try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited){p.Kill(true);await p.WaitForExitAsync();}}_=await stdout;_=await stderr;Assert.True(p.ExitCode==0,"See sanitized frontend-workflow-completion/browser.json.");
  using var verify=f.Factory.Services.CreateScope();var context=verify.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal("under-review",(await context.RecruitmentExams.AsNoTracking().SingleAsync(e=>e.Id==ids.Exam)).State);Assert.Null((await context.Set<OrganizationMembership>().AsNoTracking().SingleAsync(m=>m.Id==membership)).NotifyBookings);Assert.False((await context.Set<OrganizationMembership>().AsNoTracking().SingleAsync(m=>m.Id==membership)).NotifyEmail);Assert.Equal(0m,(await context.RecruitmentExams.AsNoTracking().SingleAsync(e=>e.Id==ids.Exam)).Score);
 }
}
