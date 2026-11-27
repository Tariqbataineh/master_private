using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Catalog;
using Wusool.Domain.Billing;
using Wusool.Domain.Bookings;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Catalog;
using Wusool.Domain.Schema.Navigation;
using Wusool.Domain.Schema.Recruitment;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class UserFinalSqlFactAttribute:FactAttribute{public UserFinalSqlFactAttribute(){if(Environment.GetEnvironmentVariable("WUSOOL_FINAL_SQL_FIXTURES")!="DESKTOP-D59CRII/Wusool_Dev/isolated-test-only")Skip="Owner-approved isolated SQL fixtures only; never ordinary regression provisioning.";}}
public sealed class UserPortalFinalSqlTests
{
 [UserFinalSqlFact]public async Task RealBrowser_AllUserPages_ProductionSqlPersistence_ExactFixtureCleanup()
 {
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;Assert.NotNull(root);var folder=Path.Combine(root.FullName,"compatibility/user-portal-final");
  using var prep=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"database-journal.json")));Assert.True(prep.RootElement.GetProperty("Ready").GetBoolean());var name=prep.RootElement.GetProperty("TemporaryDatabase").GetString()!;
  foreach(var previous in Directory.GetFiles(folder,"fixtures-*.json")){using var old=JsonDocument.Parse(await File.ReadAllTextAsync(previous));Assert.True(old.RootElement.GetProperty("cleanupSucceeded").GetBoolean(),"Previous fixture cleanup must succeed before retry.");}
  var configuration=new ConfigurationBuilder().AddUserSecrets<Program>().Build();var original=new SqlConnectionStringBuilder(configuration.GetConnectionString("Wusool"));Assert.Equal("Wusool_Dev",original.InitialCatalog);Assert.True(original.IntegratedSecurity);var test=new SqlConnectionStringBuilder(original.ConnectionString){InitialCatalog=name,ApplicationName="Wusool.UserPortal.TEST-ONLY"};
  await using var connection=new SqlConnection(test.ConnectionString);await connection.OpenAsync();await UserPortalFinalDatabase.Guard(connection,name);var ledger=new SqlFixtureLedger(Path.Combine(folder,"fixtures-"+Guid.NewGuid().ToString("N")+".json"));await ledger.Initialize(connection);
  ProfileSqliteFixture? f=null;Process? browser=null;var assertions=new List<string>();var browserPassed=false;
  try{
   f=new ProfileSqliteFixture(browser:true,hostingPort:7291,accounts:true,sqlTestDatabase:name,fixtureJournal:ledger);
   var users=new List<TestAccount>();for(int i=0;i<4;i++)users.Add(await f.Account());var stranger=await f.Account();var agent=await f.Account("Organization");var reviewer=await f.Account("Admin");
   var orgId=Guid.NewGuid();var branchId=Guid.NewGuid();var serviceId=Guid.NewGuid();var vacancyId=Guid.NewGuid();var from=Guid.NewGuid();var to=Guid.NewGuid();var completed=new List<Guid>();
   using(var scope=f.Factory.Services.CreateScope()){
    var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var org=new Organization{Id=orgId,Name="TEST-ONLY software fixture organization",Type="Other",PublicDescription="Temporary software fixtures; not an operational organization",City="TEST-ONLY City",Status="active",ApprovalStatus="approved",Version=Guid.NewGuid()};db.Add(org);await db.SaveChangesAsync();
    var branch=new Branch{Id=branchId,OrganizationId=orgId,Name="TEST-ONLY software fixture branch",City="TEST-ONLY City",Address="TEST-ONLY synthetic address; not a physical destination",Description="TEST-ONLY not measured accessibility or physical navigation",Status="published",Active=true,IsPublished=true,BookingEnabled=true,Capacity=20,AssistanceCapacity=2,MinAdvanceMinutes=0,MaxAdvanceDays=30,PendingHoldMinutes=60,Version=Guid.NewGuid()};db.Add(branch);await db.SaveChangesAsync();
    var schedule=new OperatingSchedule{Id=Guid.NewGuid(),BranchId=branchId,CreatedById=agent.Id,CreatedAt=DateTimeOffset.UtcNow,ContentHash=SHA256.HashData(Encoding.UTF8.GetBytes("TEST-ONLY schedule"))};for(int day=0;day<7;day++)schedule.Week.Add(new(){ScheduleId=schedule.Id,Day=day,IsOpen=true,Periods=[new(){ScheduleId=schedule.Id,Day=day,Position=0,OpenMinute=540,CloseMinute=1020}]});db.Add(schedule);await db.SaveChangesAsync();branch.OperatingScheduleId=schedule.Id;
    db.Add(new OrganizationMembership{Id=Guid.NewGuid(),OrganizationId=orgId,UserId=agent.Id,MembershipRole="owner",Active=true,AllBranches=true,ServiceManagement=true,BookingManagement=true,QueueManagement=true,AccessibilityEvidence=true,Reporting=true,AuditHistory=true,Version=Guid.NewGuid()});
    var subscription=new Subscription{Id=Guid.NewGuid(),OrganizationId=orgId,Origin="admin-grant",Status="active",StartDate=DateTimeOffset.UtcNow.AddDays(-1),EndDate=DateTimeOffset.UtcNow.AddDays(7),UpdatedAt=DateTimeOffset.UtcNow,Version=Guid.NewGuid()};subscription.Entitlements=new(){SubscriptionId=subscription.Id,Branches=2,OrganizationUsers=2,BookingManagement=true,ServiceManagement=true,AccessibilityEvidence=true,Reporting=true,AuditHistory=true};db.Add(subscription);db.Add(new SubscriptionGrantHistory{Id=Guid.NewGuid(),SubscriptionId=subscription.Id,ActorId=reviewer.Id,Reason="TEST-ONLY internal entitlement fixture; no payment or paid activation",At=DateTimeOffset.UtcNow,StartDate=subscription.StartDate,EndDate=subscription.EndDate,Branches=2,OrganizationUsers=2,BookingManagement=true,ServiceManagement=true,AccessibilityEvidence=true,Reporting=true,AuditHistory=true});
    db.Add(new TicketService{Id=serviceId,OrganizationId=orgId,BranchId=branchId,Name="TEST-ONLY free appointment service",Description="Software fixture only; no operational availability",Category="Other",Instructions="TEST-ONLY",DurationMinutes=30,BufferMinutes=0,Capacity=10,Active=true,Available=true,IsPublished=true,Status="published",ConfiguredById=agent.Id,ConfiguredAt=DateTimeOffset.UtcNow,Fee=0,Version=Guid.NewGuid()});await db.SaveChangesAsync();
    var floor=new BranchFloor{BranchId=branchId,Key="test-floor",Name="TEST-ONLY authored floor"};var map=new NavigationVersion{BranchId=branchId,Number=1,State="published",CreatedById=agent.Id,PublishedById=reviewer.Id,PublishedAt=DateTimeOffset.UtcNow};db.AddRange(floor,map,new NavigationNode{Id=from,NavigationVersionId=map.Id,FloorId=floor.Id,Key="a",Label="TEST-ONLY landmark A"},new NavigationNode{Id=to,NavigationVersionId=map.Id,FloorId=floor.Id,Key="b",Label="TEST-ONLY landmark B"},new NavigationEdge{NavigationVersionId=map.Id,FromNodeId=from,ToNodeId=to,Instruction="TEST-ONLY authored connection A to B; not real-world directions",Accessible=true});
    foreach(var code in new[]{"staffAssistance","elevator"}){var feature=await db.Set<AccessibilityFeature>().SingleOrDefaultAsync(x=>x.Code==code);if(feature==null){feature=new(){Code=code,Name="TEST-ONLY "+code};db.Add(feature);}db.Add(new BranchFacility{BranchId=branchId,FeatureId=feature.Id,Available=true,VerifiedAt=DateTimeOffset.UtcNow,VerifiedById=reviewer.Id,Notes="TEST-ONLY synthetic facility evidence, not a physical measurement"});}
    db.Add(new JobVacancy{Id=vacancyId,OrganizationId=orgId,BranchId=branchId,Title="TEST-ONLY job opportunity",Description="Software fixture only; not real recruitment",Qualifications="TEST-ONLY",EmploymentType="full-time",WorkArrangement="onsite",Positions=10,ClosingDate=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)),State="published",ReviewedById=reviewer.Id,ReviewedAt=DateTimeOffset.UtcNow});
    foreach(var u in users){var date=DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow,"Asia/Amman").DateTime).AddDays(-1);var start=Wusool.Infrastructure.Catalog.Bookings.Appointment(date.ToString("yyyy-MM-dd"),"12:00");var b=new Booking{Id=Guid.NewGuid(),UserId=u.Id,OrganizationId=orgId,BranchId=branchId,ServiceId=serviceId,CommandId=Guid.NewGuid(),RequestHash=RandomNumberGenerator.GetBytes(32),PassHash=RandomNumberGenerator.GetBytes(32),Reference="TEST-"+Guid.NewGuid().ToString("N"),Date=date,Time="12:00",StartsAt=start,EndsAt=start.AddMinutes(30),DurationMinutes=30,BranchName=branch.Name,ServiceName="TEST-ONLY completed visit",Address=branch.Address,City=branch.City,Status="completed",JourneyState="completed",Version=Guid.NewGuid()};db.Add(b);completed.Add(b.Id);db.Add(new UserNotification{Id=Guid.NewGuid(),OwnerId=u.Id,Title="TEST-ONLY notification",Message="Synthetic software test notification; no delivery claimed",CreatedAt=DateTimeOffset.UtcNow,Version=Guid.NewGuid()});}await db.SaveChangesAsync();
   }
   var pdf=Path.Combine(f.Root,"TEST-ONLY-cv.pdf");await File.WriteAllBytesAsync(pdf,UserProfileTests.Pdf("TEST-ONLY software fixture CV"));
   var startInfo=new ProcessStartInfo("node"){WorkingDirectory=root.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};startInfo.ArgumentList.Add(Environment.GetEnvironmentVariable("WUSOOL_FINAL_ACTIONS_ONLY")=="1"?"compatibility/user-portal-final/browser-actions.cjs":"compatibility/user-portal-final/browser.cjs");startInfo.Environment["NODE_USE_SYSTEM_CA"]="1";browser=Process.Start(startInfo)!;
   await browser.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{users,stranger,orgId,branchId,serviceId,vacancyId,from,to,completed,pdf,@base="https://localhost:7291"}));await browser.StandardInput.FlushAsync();var stderr=browser.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(20));
   while(await browser.StandardOutput.ReadLineAsync(timeout.Token) is {} line){
    if(line=="BROWSER_PASS")browserPassed=true;else if(line.StartsWith("PASS:",StringComparison.Ordinal))assertions.Add(line[5..]);
    else if(line.StartsWith("VERIFY:",StringComparison.Ordinal)){var parts=line.Split(':');if(parts.Length!=3||!Guid.TryParse(parts[2],out var id))throw new InvalidOperationException("Invalid persistence verification identifier.");using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();if(parts[1]=="booking")Assert.True(await db.Set<Booking>().AsNoTracking().AnyAsync(b=>b.Id==id&&users.Select(u=>u.Id).Contains(b.UserId)));else if(parts[1]=="cancelled")Assert.True(await db.Set<Booking>().AsNoTracking().AnyAsync(b=>b.Id==id&&b.Status=="cancelled"));else if(parts[1]=="application"){
 var application=await db.JobApplications.AsNoTracking().SingleAsync(a=>a.Id==id&&a.VacancyId==vacancyId&&a.ConsentConfirmedAt!=null);
 if(Environment.GetEnvironmentVariable("WUSOOL_FINAL_ACTIONS_ONLY")=="1"){
 var exam=new RecruitmentExam{ApplicationId=id,Title="TEST-ONLY authored exam",StartsAt=DateTimeOffset.UtcNow.AddMinutes(-1),DeadlineAt=DateTimeOffset.UtcNow.AddHours(1),DurationMinutes=30,MaxScore=100,PassScore=50,State="sent"};
 var question=new ExamQuestion{ExamId=exam.Id,Kind="single-choice",Text="TEST-ONLY option selection",Points=1};
 db.AddRange(exam,question,new ExamOption{QuestionId=question.Id,Text="TEST-ONLY answer",IsCorrect=true},new JobInterview{ApplicationId=id,OrganizationId=orgId,UserId=application.UserId,BranchId=branchId,Round=1,Mode="online",State="invited",Confirmation="pending",StartsAt=DateTimeOffset.UtcNow.AddDays(2),EndsAt=DateTimeOffset.UtcNow.AddDays(2).AddMinutes(30),Location="TEST-ONLY, no meeting provider"},new JobOffer{ApplicationId=id,Terms="TEST-ONLY synthetic software fixture",State="issued",EmploymentStatus="not-started"});await db.SaveChangesAsync();
 }}else if(parts[1]=="review")Assert.True(await db.VisitReviews.AsNoTracking().AnyAsync(r=>r.Id==id&&r.BranchId==branchId));else if(parts[1]=="journey")Assert.True(await db.NavigationJourneys.AsNoTracking().AnyAsync(j=>j.Id==id&&j.State=="user-reported-complete"));else throw new InvalidOperationException("Unknown verification kind.");assertions.Add("Independent SQL persisted "+parts[1]);await browser.StandardInput.WriteLineAsync("VERIFIED");await browser.StandardInput.FlushAsync();}
   }
   await browser.WaitForExitAsync(timeout.Token);_=await stderr;Assert.True(browser.ExitCode==0&&browserPassed,"Browser verification failed; check non-secret step report. No automatic reprovisioning.");
  }
  finally{
   if(browser is {HasExited:false}){browser.Kill(true);await browser.WaitForExitAsync();}browser?.Dispose();try{f?.Dispose();}finally{await ledger.Cleanup(connection);}
   var cols=prep.RootElement.GetProperty("Columns").Deserialize<Dictionary<string,string[]>>()!;var keys=prep.RootElement.GetProperty("Keys").Deserialize<Dictionary<string,string[]>>()!;await using var originalConnection=new SqlConnection(original.ConnectionString);await originalConnection.OpenAsync();await UserPortalFinalDatabase.Guard(originalConnection,"Wusool_Dev");var hashes=await UserPortalFinalDatabase.Fingerprints(originalConnection,cols,keys);Assert.Equal(prep.RootElement.GetProperty("BaselineHashes").Deserialize<Dictionary<string,string>>()!.OrderBy(x=>x.Key),hashes.OrderBy(x=>x.Key));
   await File.WriteAllTextAsync(Path.Combine(folder,"sql-results.json"),JsonSerializer.Serialize(new{database=name,testOnly=true,browserPassed,cleanupSucceeded=ledger.CleanupSucceeded,originalDataUnchanged=true,assertions,fixtureTablesBaseline=ledger.BaselineCounts,temporaryFixturesNeverOperational=true},new JsonSerializerOptions{WriteIndented=true}));
  }
 }
}

