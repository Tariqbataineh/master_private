using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

// Production EF services with guarded relational SQLite only. Never provisions Wusool_Dev accounts.
[Collection("WusoolCrossRoleSqlSerial")]
public sealed class UserPortalSqlIntegrationTests
{
 internal static async Task<(Guid org,Guid branch,Guid service)> Catalog(ProfileSqliteFixture f)
 {
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
  var org=new Organization{Id=Guid.NewGuid(),Name="Isolated fixture",Status="active",ApprovalStatus="approved",Version=Guid.NewGuid()};
  var branch=new Branch{Id=Guid.NewGuid(),OrganizationId=org.Id,Name="فرع",City="Amman",Active=true,IsPublished=true,Status="published",Version=Guid.NewGuid()};
  var service=new TicketService{Id=Guid.NewGuid(),BranchId=branch.Id,OrganizationId=org.Id,Name="Historical service",Description="Private sources must not be projected",Active=true,Available=true,IsPublished=true,Status="published",ConfiguredAt=DateTimeOffset.UtcNow,Version=Guid.NewGuid()};db.AddRange(org,branch,service);await db.SaveChangesAsync();return(org.Id,branch.Id,service.Id);
 }
 [Fact]public async Task CatalogProjection_IsBounded_ReadOnly_PublishedOnly_AndHistoricalServicesCannotBook()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var ids=await Catalog(f);using var scope=f.Factory.Services.CreateScope();var portal=scope.ServiceProvider.GetRequiredService<IUserPortal>();f.Queries.Reset();
  var data=await portal.CatalogAsync(default);Assert.Single(data.Organizations);Assert.Single(data.Branches);Assert.False(Assert.Single(data.Services).BookingEligible);
  Assert.DoesNotContain("CatalogSourceSnapshots",string.Join('\n',f.Queries.Commands));Assert.InRange(f.Queries.Commands.Count,3,5);Assert.Empty(scope.ServiceProvider.GetRequiredService<WusoolDbContext>().ChangeTracker.Entries());
 }
 [Fact]public async Task FavoritesPersist_Idempotently_AndCannotReadAnotherOwner()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var a=await f.Account();var b=await f.Account();var ids=await Catalog(f);
  using(var scope=f.Factory.Services.CreateScope()){
   var p=scope.ServiceProvider.GetRequiredService<IUserPortal>();await p.SetFavoriteAsync(a.Id,"organization",ids.org,true,default);await p.SetFavoriteAsync(a.Id,"organization",ids.org,true,default);Assert.Single(await p.FavoritesAsync(a.Id,default));Assert.Empty(await p.FavoritesAsync(b.Id,default));
  }
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(1,await db.OrganizationFavorites.CountAsync());}
 }
 [Fact]public async Task ReportsPersistAcrossScopes_EnforceOwnership_AndRejectStaleUpdates()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var a=await f.Account();var b=await f.Account();var ids=await Catalog(f);Guid report;Guid version;
  var input=new ReportInput(ids.branch,null,"Access issue","Real isolated test mutation",null,null,"2026-11-01");
  using(var scope=f.Factory.Services.CreateScope()){var p=scope.ServiceProvider.GetRequiredService<IUserPortal>();await p.CreateReportAsync(a.Id,input,default);var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var r=await db.AccessibilityReports.SingleAsync();report=r.Id;version=r.Version;}
  using(var scope=f.Factory.Services.CreateScope()){
   var p=scope.ServiceProvider.GetRequiredService<IUserPortal>();var denied=await Assert.ThrowsAsync<ResourceFailure>(()=>p.EditReportAsync(b.Id,report,version,input,default));Assert.Equal(404,denied.Status);
   await p.EditReportAsync(a.Id,report,version,input with{Description="Updated"},default);var stale=await Assert.ThrowsAsync<ResourceFailure>(()=>p.EditReportAsync(a.Id,report,version,input,default));Assert.Equal(412,stale.Status);
  }
  using(var scope=f.Factory.Services.CreateScope())Assert.Equal("Updated",(await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().AccessibilityReports.SingleAsync()).Description);
 }
 [Fact]public async Task UserApi_RequiresRoleAndCsrf_RejectsOwnerMassAssignment_AndPreservesExistingAuthDto()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;using var c=f.Client();Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/users/me/portal/catalog")).StatusCode);
  var a=await f.Account();Assert.Equal(HttpStatusCode.OK,(await LoginAsync(c,a,"User")).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/users/me/accessibility-reports",new{})).StatusCode);await RefreshCsrfAsync(c);
  var result=await c.PostAsJsonAsync("/api/users/me/place-submissions",new{name="New place",address=(string?)null,city=(string?)null,latitude=(decimal?)null,longitude=(decimal?)null,description=(string?)null,userId="forged"});Assert.Equal(HttpStatusCode.BadRequest,result.StatusCode);
  using var admin=f.Client();var other=await f.Account("Admin");Assert.Equal(HttpStatusCode.OK,(await LoginAsync(admin,other,"Admin")).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await admin.GetAsync("/api/users/me/portal/catalog")).StatusCode);
 }
 [Fact]public async Task UserDocument_HasServerAdapter_WithoutGlobalModeChangeOrHostingOnlyDisableRuntime()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;using var c=f.Client();var a=await f.Account();await LoginAsync(c,a,"User");
  var html=await c.GetStringAsync("/user/html/institutions.html");Assert.Contains("/migration/frontend/portal/legacy-entry.js",html);Assert.DoesNotContain("src=\"/migration/frontend/ui.js\"",html);
  var script=await c.GetStringAsync("/migration/frontend/portal/store.js");Assert.Contains("/users/me/portal/catalog",script);Assert.DoesNotContain("wusool.database.v2",script);
 }
 [Fact]public async Task PrivateImages_ValidatePersistAndDownloadOnlyForOwner_WithIdempotentUploads()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var a=await f.Account();var b=await f.Account();
  var bytes=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGNgYGD4DwABBAEAX+XDSwAAAABJRU5ErkJggg==");
  using var scope=f.Factory.Services.CreateScope();var media=scope.ServiceProvider.GetRequiredService<IUserMedia>();var key=Guid.NewGuid();
  var uploaded=await media.UploadAsync(a.Id,key,"accessibility-report","image.png","image/png",bytes,default);
  Assert.True(uploaded.Uploaded);Assert.Equal(uploaded.Id,(await media.UploadAsync(a.Id,key,"accessibility-report","image.png","image/png",bytes,default)).Id);
  Assert.Equal(bytes,(await media.DownloadAsync(a.Id,uploaded.Id,default)).Bytes);
  Assert.Equal(404,(await Assert.ThrowsAsync<ResourceFailure>(()=>media.DownloadAsync(b.Id,uploaded.Id,default))).Status);
  Assert.Equal(415,(await Assert.ThrowsAsync<ResourceFailure>(()=>media.UploadAsync(a.Id,Guid.NewGuid(),"review","file.svg","image/svg+xml",bytes,default))).Status);
  var portal=scope.ServiceProvider.GetRequiredService<IUserPortal>();await portal.CreateReportAsync(a.Id,new(null,null,"Image report","Container-validated image",null,null,null,uploaded.Id),default);
  var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(1,await db.MediaAssets.CountAsync());Assert.Equal(uploaded.Id,(await db.AccessibilityReportMedia.SingleAsync()).MediaAssetId);
  Assert.Empty(Directory.GetFiles(f.Root,"*.pending"));
 }

 [Fact]public async Task RecruitmentResponses_PersistWithOwnershipConcurrency_AndHideAnswerKeys()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var a=await f.Account();var b=await f.Account();var ids=await Catalog(f);
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var portal=scope.ServiceProvider.GetRequiredService<IUserPortal>();
  var vacancy=new Wusool.Domain.Schema.Recruitment.JobVacancy{OrganizationId=ids.org,Title="Isolated role",Description="Test only",Qualifications="Required",EmploymentType="full-time",WorkArrangement="onsite",Positions=1,ClosingDate=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),State="published"};
  var application=new Wusool.Domain.Schema.Recruitment.JobApplication{VacancyId=vacancy.Id,OrganizationId=ids.org,UserId=a.Id,Decision="pending",PrivateNotes="never disclose"};
  var offer=new Wusool.Domain.Schema.Recruitment.JobOffer{ApplicationId=application.Id,Terms="Isolated terms",State="issued",EmploymentStatus="not-started"};
  var exam=new Wusool.Domain.Schema.Recruitment.RecruitmentExam{ApplicationId=application.Id,Title="Isolated exam",StartsAt=DateTimeOffset.UtcNow.AddMinutes(-1),DeadlineAt=DateTimeOffset.UtcNow.AddHours(1),DurationMinutes=30,MaxScore=100,PassScore=50,State="sent"};
  var question=new Wusool.Domain.Schema.Recruitment.ExamQuestion{ExamId=exam.Id,Kind="single-choice",Text="Question",Points=1};var option=new Wusool.Domain.Schema.Recruitment.ExamOption{QuestionId=question.Id,Text="Selected",IsCorrect=true};
  db.AddRange(vacancy,application,offer,exam,question,option);await db.SaveChangesAsync();
  Assert.Equal(404,(await Assert.ThrowsAsync<ResourceFailure>(()=>portal.RecruitmentActionAsync(b.Id,"offers",offer.Id,offer.Version,"accepted",null,default))).Status);
  var prior=offer.Version;await portal.RecruitmentActionAsync(a.Id,"offers",offer.Id,prior,"accepted",null,default);Assert.Equal("accepted",offer.State);
  Assert.Equal(412,(await Assert.ThrowsAsync<ResourceFailure>(()=>portal.RecruitmentActionAsync(a.Id,"offers",offer.Id,prior,"declined",null,default))).Status);
  await portal.RecruitmentActionAsync(a.Id,"exams",exam.Id,exam.Version,"start",null,default);
  await portal.RecruitmentActionAsync(a.Id,"exams",exam.Id,exam.Version,"save",new[]{new JobAnswerInput(question.Id,option.Id.ToString())},default);
  f.Queries.Reset();var visible=JsonSerializer.Serialize(await portal.RecruitmentRecordsAsync(a.Id,"exams",default));Assert.Equal(4,f.Queries.Commands.Count);Assert.DoesNotContain("IsCorrect",string.Join("\n",f.Queries.Commands));Assert.DoesNotContain("IsCorrect",visible);Assert.Contains(option.Id.ToString(),visible);
  await portal.RecruitmentActionAsync(a.Id,"exams",exam.Id,exam.Version,"submit",null,default);Assert.Equal("under-review",exam.State);Assert.Equal(100m,exam.Score);Assert.False(exam.RevealScore);
  var outsider=JsonSerializer.Serialize(await portal.RecruitmentRecordsAsync(b.Id,"exams",default));Assert.DoesNotContain(exam.Id.ToString(),outsider);
  Assert.Single(await db.ExamAnswers.ToListAsync());Assert.Single(await db.JobOfferEvents.ToListAsync());
 }
 [Fact]public async Task PaginatedUserCollections_ValidateBoundsAndNeverAcceptOwnerSelectors()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;using var c=f.Client();var a=await f.Account();await LoginAsync(c,a,"User");
  foreach(var resource in new[]{"reviews","community-reviews","accessibility-reports","jobs","job-applications"}){
   var url="/api/users/me/"+resource;
   Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync(url+"?page=0")).StatusCode);
   Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync(url+"?pageSize=101")).StatusCode);
   Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync(url+"?userId=forged")).StatusCode);
   using(var scope=f.Factory.Services.CreateScope()){var service=scope.ServiceProvider.GetRequiredService<IUserPortal>();await (resource switch{"reviews"=>service.ReviewsAsync(a.Id,true,default),"community-reviews"=>service.ReviewsAsync(a.Id,false,default),"accessibility-reports"=>service.ReportsAsync(a.Id,default),"jobs"=>service.JobsAsync(default),_=>service.ApplicationsAsync(a.Id,default)});}
   var result=await c.GetFromJsonAsync<JsonElement>(url+"?page=1&pageSize=10");Assert.Equal(1,result.GetProperty("page").GetInt32());Assert.Equal(0,result.GetProperty("total").GetInt32());
  }
 }

 [Fact]public async Task Application_RequiresProfileConsentAndVersion_PreservesCareerSnapshot_AndPreventsDuplicates()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var user=await f.Account();var ids=await Catalog(f);using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var portal=scope.ServiceProvider.GetRequiredService<IUserPortal>();
  var vacancy=new Wusool.Domain.Schema.Recruitment.JobVacancy{OrganizationId=ids.org,Title="Isolated vacancy",Description="Test only",Qualifications="Required",EmploymentType="full-time",WorkArrangement="onsite",Positions=1,ClosingDate=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),State="published"};db.Add(vacancy);await db.SaveChangesAsync();
  Assert.Equal(400,(await Assert.ThrowsAsync<ResourceFailure>(()=>portal.ApplyAsync(user.Id,vacancy.Id,new(false,Guid.NewGuid(),Array.Empty<JobAnswerInput>()),default))).Status);
  Assert.Equal(409,(await Assert.ThrowsAsync<ResourceFailure>(()=>portal.ApplyAsync(user.Id,vacancy.Id,new(true,Guid.NewGuid(),Array.Empty<JobAnswerInput>()),default))).Status);
  var profile=await scope.ServiceProvider.GetRequiredService<Wusool.Application.Profiles.IUserProfileService>().SaveAsync(user.Id,true,null,new Dictionary<string,string?>{{"name","اسم مركب لا يقسم"},{"phone","0790000000"},{"skills","SQL; Accessibility"},{"major","Engineering"}},default);
  Assert.Equal(412,(await Assert.ThrowsAsync<ResourceFailure>(()=>portal.ApplyAsync(user.Id,vacancy.Id,new(true,Guid.NewGuid(),Array.Empty<JobAnswerInput>()),default))).Status);
  await portal.ApplyAsync(user.Id,vacancy.Id,new(true,profile.Version,Array.Empty<JobAnswerInput>()),default);
  Assert.Equal(409,(await Assert.ThrowsAsync<ResourceFailure>(()=>portal.ApplyAsync(user.Id,vacancy.Id,new(true,profile.Version,Array.Empty<JobAnswerInput>()),default))).Status);
  var snapshot=await db.ApplicationProfileSnapshots.SingleAsync();Assert.Equal("اسم مركب لا يقسم",snapshot.DisplayName);Assert.Null(snapshot.FirstName);Assert.Null(snapshot.LastName);Assert.Equal("SQL; Accessibility",snapshot.Skills);Assert.Equal("Engineering",snapshot.Major);Assert.Single(await db.JobApplications.ToListAsync());
 }

 [Fact]public async Task Reviews_RequireCompletedOwnedVisit_AndRetainConcurrencyAndRecreationHistory()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var a=await f.Account();var b=await f.Account();var ids=await Catalog(f);using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var p=scope.ServiceProvider.GetRequiredService<IUserPortal>();
  var booking=new Wusool.Domain.Bookings.Booking{Id=Guid.NewGuid(),UserId=a.Id,OrganizationId=ids.org,BranchId=ids.branch,ServiceId=ids.service,CommandId=Guid.NewGuid(),RequestHash=new byte[32],PassHash=new byte[32],Reference=Guid.NewGuid().ToString("N"),Date=DateOnly.FromDateTime(DateTime.UtcNow),Time="09:00",StartsAt=DateTimeOffset.UtcNow.AddHours(-2),EndsAt=DateTimeOffset.UtcNow.AddHours(-1),DurationMinutes=60,Status="completed",JourneyState="completed",Version=Guid.NewGuid()};db.Add(booking);await db.SaveChangesAsync();
  var input=new ReviewInput(booking.Id,4,"Title","Confirmed isolated visit","Accurate","Yes",new[]{"Entrance Ramp"});Assert.Equal(409,(await Assert.ThrowsAsync<ResourceFailure>(()=>p.SaveReviewAsync(b.Id,null,null,input,default))).Status);
  await p.SaveReviewAsync(a.Id,null,null,input,default);var review=await db.VisitReviews.SingleAsync();var prior=review.Version;
  await p.SaveReviewAsync(a.Id,review.Id,prior,input with{Comment="Updated description"},default);Assert.Single(await db.ReviewAccessibilityFeatures.ToListAsync());
  Assert.Equal(412,(await Assert.ThrowsAsync<ResourceFailure>(()=>p.SaveReviewAsync(a.Id,review.Id,prior,input,default))).Status);
  await p.DeleteReviewAsync(a.Id,review.Id,review.Version,default);await p.SaveReviewAsync(a.Id,null,null,input,default);Assert.Single(await db.VisitReviews.ToListAsync());Assert.False(review.IsDeleted);Assert.Single(await db.ReviewModerationEvents.ToListAsync());
 }
}
