using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class AdminRazorSqlTests
{
 [OrganizationSqlFact]public async Task RealAdminMvcCommandsAndAll51Browser_ExactCleanup(){
  var dir=new DirectoryInfo(AppContext.BaseDirectory);while(dir!=null&&!File.Exists(Path.Combine(dir.FullName,"Wusool.slnx")))dir=dir.Parent;var folder=Path.Combine(dir!.FullName,"compatibility/admin-razor-mvc");using var prep=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"database-journal.json")));Assert.True(prep.RootElement.GetProperty("Ready").GetBoolean());foreach(var file in Directory.GetFiles(folder,"fixtures-*.json")){using var previous=JsonDocument.Parse(await File.ReadAllTextAsync(file));Assert.True(previous.RootElement.GetProperty("cleanupSucceeded").GetBoolean());}
  var cfg=new ConfigurationBuilder().AddUserSecrets<Program>().Build();var cs=new SqlConnectionStringBuilder(cfg.GetConnectionString("Wusool"));Assert.Equal("Wusool_Dev",cs.InitialCatalog);Assert.True(cs.IntegratedSecurity);cs.InitialCatalog=prep.RootElement.GetProperty("TemporaryDatabase").GetString()!;await using var sql=new SqlConnection(cs.ConnectionString);await sql.OpenAsync();await UserPortalFinalDatabase.Guard(sql,cs.InitialCatalog);var ledger=new SqlFixtureLedger(Path.Combine(folder,"fixtures-"+Guid.NewGuid().ToString("N")+".json"));await ledger.Initialize(sql);ProfileSqliteFixture? f=null;Process? browser=null;var passed=false;
  try{
   f=new ProfileSqliteFixture(hostingPort:7268,accounts:true,sqlTestDatabase:cs.InitialCatalog,fixtureJournal:ledger);var admin=await f.Account("Admin");var user=await f.Account();using var client=f.Client();await LoginAsync(client,admin,"Admin");Guid id,version;using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var r=new SupportRequest{Id=Guid.NewGuid(),RequesterId=user.Id,CommandId=Guid.NewGuid(),Subject="TEST-ONLY Admin MVC case",Description="Owned clone fixture",Status="Open",CreatedAt=DateTimeOffset.UtcNow,Version=Guid.NewGuid()};db.Add(r);await db.SaveChangesAsync();id=r.Id;version=r.Version;}
   async Task<HttpResponseMessage> Save(Guid expected)=>await OrganizationRazorMvcTests.Post(client,$"/admin/actions/admin/support-requests/{id}/edit",new{status="In Progress",reason="TEST-ONLY MVC acceptance"},'"'+expected.ToString("N")+'"');
   Assert.Equal(HttpStatusCode.BadRequest,(await Save(version)).StatusCode);await RefreshCsrfAsync(client);Assert.Equal(HttpStatusCode.OK,(await Save(version)).StatusCode);Assert.Equal(HttpStatusCode.PreconditionFailed,(await Save(version)).StatusCode);using(var scope=f.Factory.Services.CreateScope())Assert.Equal("In Progress",(await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().Set<SupportRequest>().AsNoTracking().SingleAsync(r=>r.Id==id)).Status);
   var start=new ProcessStartInfo("node"){WorkingDirectory=dir.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/admin-razor-mvc/browser.cjs");browser=Process.Start(start)!;await browser.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{admin=new{email=admin.Email,password=admin.Password},user=new{email=user.Email,password=user.Password}}));browser.StandardInput.Close();var stdout=browser.StandardOutput.ReadToEndAsync();var stderr=browser.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(4));await browser.WaitForExitAsync(timeout.Token);_=await stdout;_=await stderr;Assert.True(browser.ExitCode==0,"See sanitized Admin browser evidence.");passed=true;
  }finally{if(browser is {HasExited:false}){browser.Kill(true);await browser.WaitForExitAsync();}browser?.Dispose();try{f?.Dispose();}finally{await ledger.Cleanup(sql);}await File.WriteAllTextAsync(Path.Combine(folder,"sql-results.json"),JsonSerializer.Serialize(new{passed,cleanupSucceeded=ledger.CleanupSucceeded,database=cs.InitialCatalog,originalDatabaseNotWritten=true},new JsonSerializerOptions{WriteIndented=true}));}
 }
}
