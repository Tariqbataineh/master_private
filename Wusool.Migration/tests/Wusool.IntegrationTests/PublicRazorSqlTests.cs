using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Infrastructure.Persistence;
namespace Wusool.IntegrationTests;
public sealed class PublicRazorSqlTests
{
 [OrganizationSqlFact]public async Task AnonymousPublicControls_SQL_ReadPrivacyAndExactCleanup(){
  var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null&&!File.Exists(Path.Combine(d.FullName,"Wusool.slnx")))d=d.Parent;var folder=Path.Combine(d!.FullName,"compatibility/public-razor-mvc");using var p=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"database-journal.json")));Assert.True(p.RootElement.GetProperty("Ready").GetBoolean());foreach(var prior in Directory.GetFiles(folder,"fixtures-*.json")){using var j=JsonDocument.Parse(await File.ReadAllTextAsync(prior));Assert.True(j.RootElement.GetProperty("cleanupSucceeded").GetBoolean());}
  var cfg=new ConfigurationBuilder().AddUserSecrets<Program>().Build();var cs=new SqlConnectionStringBuilder(cfg.GetConnectionString("Wusool"));Assert.Equal("Wusool_Dev",cs.InitialCatalog);Assert.True(cs.IntegratedSecurity);cs.InitialCatalog=p.RootElement.GetProperty("TemporaryDatabase").GetString()!;await using var sql=new SqlConnection(cs.ConnectionString);await sql.OpenAsync();await UserPortalFinalDatabase.Guard(sql,cs.InitialCatalog);var ledger=new SqlFixtureLedger(Path.Combine(folder,"fixtures-"+Guid.NewGuid().ToString("N")+".json"));await ledger.Initialize(sql);ProfileSqliteFixture? f=null;Process? browser=null;bool passed=false;
  try{
   f=new ProfileSqliteFixture(hostingPort:7268,accounts:true,sqlTestDatabase:cs.InitialCatalog,fixtureJournal:ledger);var ids=await UserPortalSqlIntegrationTests.Catalog(f);var user=await f.Account();
   using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var b=await db.Set<Wusool.Domain.Catalog.Branch>().SingleAsync(b=>b.Id==ids.branch);b.Name="TEST-ONLY Public Branch";b.City="TEST-ONLY City";db.Add(new Wusool.Domain.Catalog.Branch{Id=Guid.NewGuid(),OrganizationId=ids.org,Name="PRIVATE_UNPUBLISHED_PUBLIC_TEST",City="Private city",Status="draft",Active=true,IsPublished=false,Version=Guid.NewGuid()});await db.SaveChangesAsync();}
   using var client=f.Client();var read=await client.GetAsync("/visitor/actions/places?search=TEST-ONLY%20Public%20Branch");Assert.Equal(HttpStatusCode.OK,read.StatusCode);var data=await read.Content.ReadFromJsonAsync<JsonElement>();Assert.Contains(data.GetProperty("items").EnumerateArray(),r=>r.GetProperty("id").GetGuid()==ids.branch);Assert.DoesNotContain("PRIVATE_UNPUBLISHED_PUBLIC_TEST",await client.GetStringAsync("/visitor/actions/places"));
   var start=new ProcessStartInfo("node"){WorkingDirectory=d.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/public-razor-mvc/browser.cjs");browser=Process.Start(start)!;await browser.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{branchId=ids.branch,user=new{email=user.Email,password=user.Password}}));browser.StandardInput.Close();var output=browser.StandardOutput.ReadToEndAsync();var errors=browser.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(4));await browser.WaitForExitAsync(timeout.Token);_=await output;_=await errors;Assert.True(browser.ExitCode==0,"See sanitized Public browser evidence.");passed=true;
  }finally{if(browser is {HasExited:false}){browser.Kill(true);await browser.WaitForExitAsync();}browser?.Dispose();try{f?.Dispose();}finally{await ledger.Cleanup(sql);}await File.WriteAllTextAsync(Path.Combine(folder,"sql-results.json"),JsonSerializer.Serialize(new{passed,cleanupSucceeded=ledger.CleanupSucceeded,originalDatabaseNotWritten=true},new JsonSerializerOptions{WriteIndented=true}));}
 }
}
