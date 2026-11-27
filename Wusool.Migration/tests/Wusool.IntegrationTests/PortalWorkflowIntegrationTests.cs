using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Recruitment;
using Wusool.Domain.Communication;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
// Isolated SQLite only. Never provisions accounts or catalog records in Wusool_Dev.
public sealed class PortalWorkflowIntegrationTests
{
 static async Task<HttpResponseMessage> Post(HttpClient c,string path,Guid version,object body){var r=new HttpRequestMessage(HttpMethod.Post,path){Content=JsonContent.Create(body)};r.Headers.TryAddWithoutValidation("If-Match",'"'+version.ToString("N")+'"');return await c.SendAsync(r);}
 [Fact]public async Task BranchSubmissionAndAdminReview_EnforceRolesCsrfScopeAndConcurrency()
 {
  using var f=new ProfileSqliteFixture();var setup=await ManagementIntegrationTests.Setup(f);using var admin=setup.admin;using var org=f.Client();await LoginAsync(org,setup.representative,"Organization");
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var b=new Branch{Id=Guid.NewGuid(),OrganizationId=setup.org,Name="Isolated branch",DetailsComplete=true,Status="draft",Version=Guid.NewGuid()};db.Add(b);await db.SaveChangesAsync();var original=b.Version;
  Assert.Equal(HttpStatusCode.BadRequest,(await Post(org,$"/api/branches/{b.Id}/submit-review",original,new{confirmed=true})).StatusCode);await RefreshCsrfAsync(org);
  Assert.Equal(HttpStatusCode.NotFound,(await Post(org,$"/api/branches/{Guid.NewGuid()}/submit-review",original,new{confirmed=true})).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await Post(org,$"/api/branches/{b.Id}/submit-review",original,new{confirmed=true,organizationId=setup.org})).StatusCode);
  var sent=await Post(org,$"/api/branches/{b.Id}/submit-review",original,new{confirmed=true});Assert.Equal(HttpStatusCode.OK,sent.StatusCode);var current=(await sent.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("version").GetGuid();
  Assert.Equal(HttpStatusCode.Forbidden,(await Post(org,$"/api/admin/branches/{b.Id}/review",current,new{decision="approved",reason="Unauthorized"})).StatusCode);
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await Post(admin,$"/api/admin/branches/{b.Id}/review",original,new{decision="approved",reason="Controlled review"})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await Post(admin,$"/api/admin/branches/{b.Id}/review",current,new{decision="approved",reason="Controlled review"})).StatusCode);await db.Entry(b).ReloadAsync();Assert.True(b.IsPublished);Assert.False(b.BookingEnabled);Assert.Null(b.OperatingScheduleId);Assert.Equal(2,await db.BranchReviewDecisions.CountAsync());
  var history=await org.GetFromJsonAsync<JsonElement>("/api/organizations/me/history");Assert.Contains(history.GetProperty("items").EnumerateArray(),x=>x.GetProperty("target").GetString()==b.Id.ToString());
  using var anonymous=f.Client();Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync("/api/admin/portal/dashboard")).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await org.GetAsync("/api/admin/portal/dashboard")).StatusCode);
  foreach(var page in new[]{"admin-dashboard","admin-branches","recruitment"}){var html=await admin.GetStringAsync("/admin/html/"+page+".html");Assert.Contains("/migration/admin/boundary.js",html);Assert.DoesNotContain("src=\"/migration/frontend/ui.js\"",html);}
  Assert.Contains("/migration/management/admin-organizations.js",await admin.GetStringAsync("/admin/html/admin-organizations.html")); // registration review lives in the unified organizations tableAssert.Equal(HttpStatusCode.Forbidden,(await org.GetAsync("/migration/admin/start.js")).StatusCode);
 }
 [Fact]public async Task VacancyModeration_OnlyAdminCanPublishReviewedVacancy_AndRejectsStale()
 {
  using var f=new ProfileSqliteFixture();var setup=await ManagementIntegrationTests.Setup(f);using var admin=setup.admin;using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var v=new JobVacancy{OrganizationId=setup.org,Title="Isolated vacancy",Description="Fixture",Qualifications="Required",EmploymentType="full-time",WorkArrangement="onsite",Positions=1,ClosingDate=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),State="review"};db.Add(v);await db.SaveChangesAsync();var original=v.Version;
  Assert.Equal(HttpStatusCode.OK,(await Post(admin,$"/api/admin/recruitment/vacancies/{v.Id}/review",original,new{decision="published",reason="Controlled moderation"})).StatusCode);
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await Post(admin,$"/api/admin/recruitment/vacancies/{v.Id}/review",original,new{decision="rejected",reason="Stale"})).StatusCode);await db.Entry(v).ReloadAsync();Assert.Equal("published",v.State);Assert.NotNull(v.ReviewedById);
 }
 [Fact]public async Task InterviewOutcomeAndEmploymentStart_Persist_RejectPrematureAndForeignRequests()
 {
  using var f=new ProfileSqliteFixture();var setup=await ManagementIntegrationTests.Setup(f);using var admin=setup.admin;using var org=f.Client();await LoginAsync(org,setup.representative,"Organization");await RefreshCsrfAsync(org);using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var v=new JobVacancy{OrganizationId=setup.org,Title="Isolated vacancy",Description="Fixture",Qualifications="Required",EmploymentType="full-time",WorkArrangement="onsite",Positions=1,ClosingDate=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),State="published"};db.Add(v);var app=new JobApplication{VacancyId=v.Id,OrganizationId=setup.org,UserId=setup.representative.Id,Decision="pending"};db.Add(app);var i=new JobInterview{ApplicationId=app.Id,OrganizationId=setup.org,UserId=app.UserId,StartsAt=DateTimeOffset.UtcNow.AddHours(-2),EndsAt=DateTimeOffset.UtcNow.AddHours(-1),Round=1,Mode="online",State="confirmed",Confirmation="confirmed"};db.Add(i);await db.SaveChangesAsync();
  var outcome=new{action="accepted",message="Explicit candidate outcome",privateEvaluation="Private fixture",employmentStartAt=DateTimeOffset.UtcNow.AddDays(1)};
  Assert.Equal(HttpStatusCode.NotFound,(await Post(org,$"/api/organizations/me/recruitment/interviews/{Guid.NewGuid()}/actions",i.Version,outcome)).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await Post(org,$"/api/organizations/me/recruitment/interviews/{i.Id}/actions",i.Version,outcome)).StatusCode);await db.Entry(app).ReloadAsync();Assert.Equal("proceed-to-offer",app.Decision);Assert.Equal("not-started",app.EmploymentStatus);
  Assert.Equal(HttpStatusCode.Conflict,(await Post(org,$"/api/organizations/me/recruitment/applications/{app.Id}/employment-start",app.Version,new{})).StatusCode);
  // Controlled fixture clock state, not a production workflow or SQL Server record.
  // Offer issued and accepted by the candidate (offer flow has its own coverage); then the start date is reached.
  db.JobOffers.Add(new JobOffer{ApplicationId=app.Id,Terms="Fixture offer",State="accepted",EmploymentStatus="awaiting-start",RespondedAt=DateTimeOffset.UtcNow});app.Decision="accepted";app.EmploymentStatus="awaiting-start";
  app.EmploymentStartAt=DateTimeOffset.UtcNow.AddMinutes(-1);await db.SaveChangesAsync();Assert.Equal(HttpStatusCode.OK,(await Post(org,$"/api/organizations/me/recruitment/applications/{app.Id}/employment-start",app.Version,new{})).StatusCode);await db.Entry(app).ReloadAsync();Assert.Equal("start-confirmed",app.EmploymentStatus);Assert.NotNull(app.StartedAt);
  var userCopy=await org.GetFromJsonAsync<JsonElement>("/api/organizations/me/recruitment/interviews");Assert.Equal("Private fixture",userCopy.GetProperty("items")[0].GetProperty("privateEvaluation").GetString());Assert.True(await db.Set<UserNotification>().AnyAsync(n=>n.OwnerId==app.UserId));
 }
}
