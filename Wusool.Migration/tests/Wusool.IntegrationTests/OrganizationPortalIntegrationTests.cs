using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Application.Catalog;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
// Production services/Identity with isolated relational SQLite only. No real SQL provisioning or writes.
public sealed class OrganizationPortalIntegrationTests
{
 static object Vacancy()=>new{title="Isolated vacancy",description="Controlled test only",responsibilities=(string?)null,qualifications="Required",skills=(string?)null,employmentType="full-time",workArrangement="onsite",positions=1,branchId=(Guid?)null,closingDate=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)).ToString("yyyy-MM-dd"),accommodations=(string?)null,questions=new[]{new{label="Confirmed question",required=true}}};
 [Fact]public async Task Vacancies_Persist_SubmitForReview_RejectPublishingAndStaleWrites()
 {
  using var f=new ProfileSqliteFixture();var s=await ManagementIntegrationTests.Setup(f);using var admin=s.admin;using var c=f.Client();Assert.Equal(HttpStatusCode.OK,(await LoginAsync(c,s.representative,"Organization")).StatusCode);await RefreshCsrfAsync(c);
  var created=await c.PostAsJsonAsync("/api/organizations/me/recruitment/vacancies",Vacancy());Assert.Equal(HttpStatusCode.OK,created.StatusCode);var value=await created.Content.ReadFromJsonAsync<JsonElement>();var id=value.GetProperty("id").GetGuid();var token='"'+value.GetProperty("revision").GetGuid().ToString("N")+'"';
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(s.org,(await db.JobVacancies.SingleAsync()).OrganizationId);Assert.Single(await db.VacancyQuestions.ToListAsync());}
  async Task<HttpResponseMessage> Action(string action,string tag){var request=new HttpRequestMessage(HttpMethod.Post,$"/api/organizations/me/recruitment/vacancies/{id}/actions"){Content=JsonContent.Create(new{action})};request.Headers.TryAddWithoutValidation("If-Match",tag);return await c.SendAsync(request);}
  Assert.Equal(HttpStatusCode.Conflict,(await Action("published",token)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await Action("review",token)).StatusCode);Assert.Equal(HttpStatusCode.PreconditionFailed,(await Action("closed",token)).StatusCode);
  using var check=f.Factory.Services.CreateScope();Assert.Equal("review",(await check.ServiceProvider.GetRequiredService<WusoolDbContext>().JobVacancies.SingleAsync()).State);
 }
 [Fact]public async Task Support_RequiresCsrf_IsIdempotent_AndRejectsOwnerInjection()
 {
  using var f=new ProfileSqliteFixture();var s=await ManagementIntegrationTests.Setup(f);using var admin=s.admin;using var c=f.Client();await LoginAsync(c,s.representative,"Organization");
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/organizations/me/support-requests",new{subject="Test",description="Test"})).StatusCode);await RefreshCsrfAsync(c);c.DefaultRequestHeaders.Add("Idempotency-Key",Guid.NewGuid().ToString());
  var body=new{subject="Isolated organization support",description="Controlled fixture"};Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/organizations/me/support-requests",body)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/organizations/me/support-requests",body)).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/organizations/me/support-requests",new{subject="Test",description="Test",organizationId=Guid.NewGuid()})).StatusCode);
  using var scope=f.Factory.Services.CreateScope();Assert.Equal(s.org,(await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().Set<Wusool.Domain.Communication.SupportRequest>().SingleAsync()).OrganizationId);
 }
 [Fact]public async Task OrganizationPagesAndReads_RequireVerifiedMembership_AndNoBrowserBusinessRuntime()
 {
  using var f=new ProfileSqliteFixture();using var anonymous=f.Client();Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync("/api/organizations/me/portal/dashboard")).StatusCode);var s=await ManagementIntegrationTests.Setup(f);using var admin=s.admin;using var c=f.Client();await LoginAsync(c,s.representative,"Organization");
  foreach(var page in new[]{"organization-dashboard","recruitment","visitor-tickets","help-support","visit-reviews"}){var html=await c.GetStringAsync("/org/html/"+page+".html");Assert.Contains("/migration/organization/boundary.js",html);Assert.DoesNotContain("src=\"/migration/frontend/ui.js\"",html);}
  Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync("/api/organizations/me/portal/dashboard?organizationId="+Guid.NewGuid())).StatusCode);
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();f.Queries.Reset();await scope.ServiceProvider.GetRequiredService<IOrganizationPortal>().DashboardAsync(s.representative.Id,default);Assert.InRange(f.Queries.Commands.Count,5,9);Assert.Empty(db.ChangeTracker.Entries());var member=await db.Set<Wusool.Domain.Catalog.OrganizationMembership>().SingleAsync();member.Active=false;await db.SaveChangesAsync();}
  Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/organizations/me/portal/dashboard")).StatusCode);var denied=await c.GetAsync("/org/html/organization-dashboard.html");Assert.Equal(HttpStatusCode.Redirect,denied.StatusCode);Assert.StartsWith("/org/html/organization-login.html",denied.Headers.Location!.OriginalString);
 }
 [Fact]public async Task OrganizationCannotReadAnotherOrganizationsVacancyOrOperateWithoutSubscription()
 {
  using var f=new ProfileSqliteFixture();var s=await ManagementIntegrationTests.Setup(f);using var admin=s.admin;using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var service=scope.ServiceProvider.GetRequiredService<IOrganizationPortal>();
  Assert.Equal(404,(await Assert.ThrowsAsync<ResourceFailure>(()=>service.VacancyActionAsync(s.representative.Id,Guid.NewGuid(),Guid.NewGuid(),"review",default))).Status);
  var sub=await db.Set<Wusool.Domain.Billing.Subscription>().SingleAsync();sub.Status="inactive";await db.SaveChangesAsync();
  Assert.Equal(403,(await Assert.ThrowsAsync<ResourceFailure>(()=>service.SaveVacancyAsync(s.representative.Id,null,null,new("Vacancy","Description",null,"Required",null,"full-time","onsite",1,null,"2099-01-01",null,Array.Empty<VacancyQuestionInput>()),default))).Status);
 }

 [Fact]public async Task Settings_SaveOnlyVerifiedOwnerContact_RejectStaleAndMassAssignment()
 {
  using var f=new ProfileSqliteFixture();var s=await ManagementIntegrationTests.Setup(f);using var admin=s.admin;using var c=f.Client();await LoginAsync(c,s.representative,"Organization");await RefreshCsrfAsync(c);
  var initial=await c.GetFromJsonAsync<JsonElement>("/api/organizations/me/settings");Assert.True(initial.GetProperty("canEdit").GetBoolean());var version=initial.GetProperty("version").GetGuid();
  async Task<HttpResponseMessage> Patch(object body){var q=new HttpRequestMessage(HttpMethod.Patch,"/api/organizations/me/settings"){Content=JsonContent.Create(body)};q.Headers.TryAddWithoutValidation("If-Match",'"'+version.ToString("N")+'"');return await c.SendAsync(q);}
  var body=new{contact=new{email="contact@example.invalid",phone="0790000000",address="Controlled fixture",website="https://example.invalid",description="Contact test"},representative=(object?)null};
  Assert.Equal(HttpStatusCode.BadRequest,(await Patch(new{contact=body.contact,organizationId=Guid.NewGuid()})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await Patch(body)).StatusCode);Assert.Equal(HttpStatusCode.PreconditionFailed,(await Patch(body)).StatusCode);
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal("contact@example.invalid",(await db.Set<Wusool.Domain.Catalog.Organization>().SingleAsync()).ContactEmail);Assert.NotEqual("contact@example.invalid",s.representative.Email);Assert.Empty(await db.OrganizationLegalProfiles.ToListAsync());
  var membership=await db.Set<Wusool.Domain.Catalog.OrganizationMembership>().SingleAsync();membership.MembershipRole="manager";await db.SaveChangesAsync();
  var service=scope.ServiceProvider.GetRequiredService<IOrganizationPortal>();Assert.Equal(403,(await Assert.ThrowsAsync<ResourceFailure>(()=>service.SaveSettingsAsync(s.representative.Id,version,new(new("contact@example.invalid",null,null,null,null),null),default))).Status);
 }
 [Fact]public async Task Recruitment_DecisionOfferExam_PersistWithScopeCsrfAndVersions()
 {
  using var f=new ProfileSqliteFixture();var s=await ManagementIntegrationTests.Setup(f);using var admin=s.admin;using var c=f.Client();await LoginAsync(c,s.representative,"Organization");await RefreshCsrfAsync(c);
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var vacancy=new Wusool.Domain.Schema.Recruitment.JobVacancy{OrganizationId=s.org,Title="Controlled vacancy",Description="Fixture",Qualifications="Required",EmploymentType="full-time",WorkArrangement="onsite",Positions=1,ClosingDate=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(20)),State="published"};db.Add(vacancy);
  var app=new Wusool.Domain.Schema.Recruitment.JobApplication{VacancyId=vacancy.Id,OrganizationId=s.org,UserId=s.representative.Id,TitleSnapshot=vacancy.Title,Decision="pending",ConsentConfirmedAt=DateTimeOffset.UtcNow};db.Add(app);await db.SaveChangesAsync();var original=app.Version;
  async Task<HttpResponseMessage> Post(string path,Guid version,object body){var q=new HttpRequestMessage(HttpMethod.Post,path){Content=JsonContent.Create(body)};q.Headers.TryAddWithoutValidation("If-Match",'"'+version.ToString("N")+'"');return await c.SendAsync(q);}
  var path=$"/api/organizations/me/recruitment/applications/{app.Id}";
  Assert.Equal(HttpStatusCode.NotFound,(await Post($"/api/organizations/me/recruitment/applications/{Guid.NewGuid()}/decision",original,new{decision="continue",message=""})).StatusCode);
  var decision=await Post(path+"/decision",original,new{decision="proceed-to-offer",message="Reviewed"});Assert.Equal(HttpStatusCode.OK,decision.StatusCode);var current=(await decision.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revision").GetGuid();
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await Post(path+"/offer",original,new{terms="Explicit terms"})).StatusCode);Assert.Equal(HttpStatusCode.OK,(await Post(path+"/offer",current,new{terms="Explicit terms"})).StatusCode);
  await db.Entry(app).ReloadAsync();Assert.Equal(HttpStatusCode.Conflict,(await Post(path+"/offer",app.Version,new{terms="Duplicate"})).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await Post(path+"/exams",app.Version,new{startAt=DateTimeOffset.UtcNow.AddHours(1),deadlineAt=DateTimeOffset.UtcNow.AddHours(2),durationMinutes=30,maxScore=100,passScore=50,questions=new[]{new{type="multiple-choice",text="Question",points=100,options=new[]{"A","B"},correct="C"}}})).StatusCode);
  var exam=await Post(path+"/exams",app.Version,new{startAt=DateTimeOffset.UtcNow.AddHours(1),deadlineAt=DateTimeOffset.UtcNow.AddHours(2),durationMinutes=30,maxScore=100,passScore=50,questions=new[]{new{type="multiple-choice",text="Question",points=100,options=new[]{"A","B"},correct="A"}}});Assert.Equal(HttpStatusCode.OK,exam.StatusCode);
  var list=await c.GetFromJsonAsync<JsonElement>("/api/organizations/me/recruitment/exams");Assert.Equal("A",list.GetProperty("items")[0].GetProperty("questions")[0].GetProperty("correct").GetString());Assert.Single(await db.JobOffers.AsNoTracking().ToListAsync());Assert.Single(await db.RecruitmentExams.AsNoTracking().ToListAsync());Assert.Equal(2,await db.ExamOptions.CountAsync());
  var e=await db.RecruitmentExams.SingleAsync();e.State="under-review";e.Score=75;await db.SaveChangesAsync();
  Assert.Equal(HttpStatusCode.OK,(await Post($"/api/organizations/me/recruitment/exams/{e.Id}/review",e.Version,new{})).StatusCode);await db.Entry(e).ReloadAsync();Assert.Equal("reviewed",e.State);
  Assert.Equal(HttpStatusCode.OK,(await Post($"/api/organizations/me/recruitment/exams/{e.Id}/visibility",e.Version,new{visible=true})).StatusCode);await db.Entry(e).ReloadAsync();Assert.True(e.RevealScore);
 }
}
