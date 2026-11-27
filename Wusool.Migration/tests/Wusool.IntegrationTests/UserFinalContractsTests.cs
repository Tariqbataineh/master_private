using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Application.Catalog;
using Wusool.Domain.Bookings;
using Wusool.Domain.Schema.Recruitment;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class UserFinalContractsTests
{
 [Fact]public async Task CatalogScores_UseOnlyReviewedNonDemoAssessments_WithoutNPlusOne(){
  using var f=new ProfileSqliteFixture();var ids=await UserPortalSqlIntegrationTests.Catalog(f);var reviewer=await f.Account();using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
  var verified=new Wusool.Domain.Schema.Catalog.BranchAccessibilityAssessment{BranchId=ids.branch,Source="TEST-only",Score=72,VerifiedAt=DateTimeOffset.UtcNow,VerifiedById=reviewer.Id};
  db.AddRange(verified,new Wusool.Domain.Schema.Catalog.BranchAccessibilityAssessment{BranchId=ids.branch,Source="TEST-only",Score=99,IsDemo=true,VerifiedAt=DateTimeOffset.UtcNow.AddSeconds(1),VerifiedById=reviewer.Id},new Wusool.Domain.Schema.Catalog.BranchAccessibilityAssessment{BranchId=ids.branch,Source="TEST-only",Score=98});await db.SaveChangesAsync();f.Queries.Reset();var service=scope.ServiceProvider.GetRequiredService<IUserPortal>();var data=await service.CatalogAsync(default);Assert.Equal(72,data.Branches.Single().AccessibilityScore);Assert.True(f.Queries.Commands.Count<=6,"Bounded catalog projections, not per-branch queries.");Assert.DoesNotContain("PasswordHash",string.Join("\n",f.Queries.Commands));db.Remove(verified);await db.SaveChangesAsync();Assert.Null((await service.CatalogAsync(default)).Branches.Single().AccessibilityScore);
 }
 [Fact]public async Task PublishedHours_DoNotExposePrivateAuthors_AndNeedUserRole()
 {
  using var f=new ProfileSqliteFixture();var ids=await UserPortalSqlIntegrationTests.Catalog(f);using var c=f.Client();var url=$"/api/users/me/branches/{ids.branch}/hours";
  Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync(url)).StatusCode);await LoginAsync(c,await f.Account());Assert.False((await c.GetFromJsonAsync<JsonElement>(url)).GetProperty("exists").GetBoolean());Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync(url+"?owner=forged")).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync($"/api/users/me/branches/{Guid.NewGuid()}/hours")).StatusCode);
  using var admin=f.Client();await LoginAsync(admin,await f.Account("Admin"),"Admin");Assert.Equal(HttpStatusCode.Forbidden,(await admin.GetAsync(url)).StatusCode);
 }
 [Fact]public async Task InPersonResponse_RequiresOwnedRealLinkedVisit_AndDeclinesAtomically()
 {
  using var f=new ProfileSqliteFixture();var ids=await UserPortalSqlIntegrationTests.Catalog(f);var user=await f.Account();var other=await f.Account();using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var service=scope.ServiceProvider.GetRequiredService<IUserPortal>();
  var v=new JobVacancy{OrganizationId=ids.org,Title="TEST-only",Positions=1,State="published",ClosingDate=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7))};var a=new JobApplication{VacancyId=v.Id,OrganizationId=ids.org,UserId=user.Id,Decision="pending"};var start=DateTimeOffset.UtcNow.AddDays(3);var interview=new JobInterview{ApplicationId=a.Id,OrganizationId=ids.org,UserId=user.Id,BranchId=ids.branch,State="invited",Confirmation="pending",Mode="in-person",Round=1,StartsAt=start,EndsAt=start.AddMinutes(30)};db.AddRange(v,a,interview);await db.SaveChangesAsync();
  Assert.Equal(409,(await Assert.ThrowsAsync<ResourceFailure>(()=>service.RecruitmentActionAsync(user.Id,"interviews",interview.Id,interview.Version,"confirmed",null,default))).Status);
  var visit=new Booking{Id=Guid.NewGuid(),UserId=user.Id,OrganizationId=ids.org,BranchId=ids.branch,ServiceId=ids.service,CommandId=Guid.NewGuid(),RequestHash=new byte[32],PassHash=new byte[32],Reference="TEST-only",Date=DateOnly.FromDateTime(start.DateTime),Time="12:00",StartsAt=start,EndsAt=start.AddMinutes(30),DurationMinutes=30,Status="pending",JourneyState="none",Version=Guid.NewGuid()};db.Add(visit);interview.BookingId=visit.Id;await db.SaveChangesAsync();
  Assert.Equal(404,(await Assert.ThrowsAsync<ResourceFailure>(()=>service.RecruitmentActionAsync(other.Id,"interviews",interview.Id,interview.Version,"confirmed",null,default))).Status);
  var stale=interview.Version;await service.RecruitmentActionAsync(user.Id,"interviews",interview.Id,interview.Version,"confirmed",null,default);Assert.Equal("pending",visit.Status);Assert.Equal(412,(await Assert.ThrowsAsync<ResourceFailure>(()=>service.RecruitmentActionAsync(user.Id,"interviews",interview.Id,stale,"declined",null,default))).Status);
  await service.RecruitmentActionAsync(user.Id,"interviews",interview.Id,interview.Version,"declined",null,default);await db.Entry(visit).ReloadAsync();Assert.Equal("cancelled",visit.Status);Assert.Equal("declined",interview.State);Assert.Equal(2,await db.InterviewEvents.CountAsync());
 }
}
