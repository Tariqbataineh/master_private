using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Web.Configuration;

namespace Wusool.IntegrationTests;

public sealed class OrganizationSqlFactAttribute:FactAttribute
{public OrganizationSqlFactAttribute(){if(Environment.GetEnvironmentVariable("WUSOOL_ORGANIZATION_SQL_TEST")!="approved-isolated-clone")Skip="Explicit owned SQL clone gate required.";}}

public sealed class OrganizationRazorAcceptanceTests
{
 [Fact] public async Task IsolatedBrowser_ChangedFormsPreflight()
 {
  using var f=new ProfileSqliteFixture(hostingPort:7298,accounts:true);var data=await OrganizationRazorMvcTests.VerifyOperations(f);await OrganizationCompletionTests.Verify(f,data);var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;
  var start=new ProcessStartInfo("node"){WorkingDirectory=root!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/organization-razor-mvc/browser.cjs");start.Environment["NODE_USE_SYSTEM_CA"]="1";using var p=Process.Start(start)!;await p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{account=data.representative,branchId=data.branch,pages=Array.Empty<object>(),settingsOnly=true,actionsPreflight=true,@base="https://localhost:7298"}));p.StandardInput.Close();var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(2));try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited)p.Kill(true);}_=await output;_=await error;Assert.True(p.ExitCode==0,"See sanitized browser-results.json; isolated SQLite only.");
 }
 [OrganizationSqlFact] public async Task RealSqlMvcAndBoundedAllPageBrowser_ExactCleanup()
 {
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;Assert.NotNull(root);
  var folder=Path.Combine(root.FullName,"compatibility/organization-razor-mvc");using var prep=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"database-journal.json")));Assert.True(prep.RootElement.GetProperty("Ready").GetBoolean());var name=prep.RootElement.GetProperty("TemporaryDatabase").GetString()!;
  foreach(var previous in Directory.GetFiles(folder,"fixtures-*.json")){using var old=JsonDocument.Parse(await File.ReadAllTextAsync(previous));Assert.True(old.RootElement.GetProperty("cleanupSucceeded").GetBoolean(),"Recover prior exact-ID fixture cleanup before another run.");}
  var cfg=new ConfigurationBuilder().AddUserSecrets<Program>().Build();var original=new SqlConnectionStringBuilder(cfg.GetConnectionString("Wusool"));Assert.Equal("Wusool_Dev",original.InitialCatalog);Assert.True(original.IntegratedSecurity);var test=new SqlConnectionStringBuilder(original.ConnectionString){InitialCatalog=name};
  await using var connection=new SqlConnection(test.ConnectionString);await connection.OpenAsync();await UserPortalFinalDatabase.Guard(connection,name);var ledger=new SqlFixtureLedger(Path.Combine(folder,"fixtures-"+Guid.NewGuid().ToString("N")+".json"));await ledger.Initialize(connection);
  ProfileSqliteFixture? f=null;Process? browser=null;bool sqlPassed=false,browserPassed=false;
  try{
   f=new ProfileSqliteFixture(hostingPort:7298,accounts:true,sqlTestDatabase:name,fixtureJournal:ledger);
   var data=await OrganizationRazorMvcTests.VerifyOperations(f);await OrganizationCompletionTests.Verify(f,data);await OrganizationServiceConfigurationTests.Verify(f,data);sqlPassed=true;
   var env=f.Factory.Services.GetRequiredService<IWebHostEnvironment>();var pages=CompleteFrontendHosting.Inventory(env).Pages.Where(p=>p.Source.StartsWith("org/html/",StringComparison.Ordinal)).Select(p=>new{p.Route,p.Role}).ToArray();
   var start=new ProcessStartInfo("node"){WorkingDirectory=root.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/organization-razor-mvc/browser.cjs");start.Environment["NODE_USE_SYSTEM_CA"]="1";browser=Process.Start(start)!;
   await browser.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{account=data.representative,branchId=data.branch,pages,@base="https://localhost:7298"}));browser.StandardInput.Close();var output=browser.StandardOutput.ReadToEndAsync();var error=browser.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(5));await browser.WaitForExitAsync(timeout.Token);_=await error;browserPassed=browser.ExitCode==0&&(await output).Contains("ORGANIZATION_BROWSER_PASS",StringComparison.Ordinal);Assert.True(browserPassed,"See sanitized browser-results.json. SQL and browser checks are reported separately.");
  }
  finally{
   if(browser is {HasExited:false}){browser.Kill(true);await browser.WaitForExitAsync();}browser?.Dispose();try{f?.Dispose();}finally{await ledger.Cleanup(connection);}
   await using var actual=new SqlConnection(original.ConnectionString);await actual.OpenAsync();await UserPortalFinalDatabase.Guard(actual,"Wusool_Dev");var cols=prep.RootElement.GetProperty("Columns").Deserialize<Dictionary<string,string[]>>()!;var keys=prep.RootElement.GetProperty("Keys").Deserialize<Dictionary<string,string[]>>()!;var hashes=await UserPortalFinalDatabase.Fingerprints(actual,cols,keys);Assert.Equal(prep.RootElement.GetProperty("BaselineHashes").Deserialize<Dictionary<string,string>>()!.OrderBy(x=>x.Key),hashes.OrderBy(x=>x.Key));
   await File.WriteAllTextAsync(Path.Combine(folder,"sql-results.json"),JsonSerializer.Serialize(new{database=name,sqlPassed,browserPassed,cleanupSucceeded=ledger.CleanupSucceeded,originalRecordsUnchanged=true,baselineCounts=ledger.BaselineCounts,testFixturesNeverOperational=true},new JsonSerializerOptions{WriteIndented=true}));
  }
 }
}
