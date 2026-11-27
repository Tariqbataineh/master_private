using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class UserNativeSupportSqlTests
{
 [UserFinalSqlFact]public async Task ActualNativeMvcForm_PrgReceipt_SqlPersistence_AndExactCleanup()
 {
  Assert.Equal("razor-prg",Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE"));var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;var folder=Path.Combine(root!.FullName,"compatibility/user-razor-mvc/prg-sql");using var prep=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"database-journal.json")));Assert.True(prep.RootElement.GetProperty("Ready").GetBoolean());var name=prep.RootElement.GetProperty("TemporaryDatabase").GetString()!;
  foreach(var previous in Directory.GetFiles(folder,"fixtures-*.json")){using var j=JsonDocument.Parse(await File.ReadAllTextAsync(previous));Assert.True(j.RootElement.GetProperty("cleanupSucceeded").GetBoolean());}
  var config=new ConfigurationBuilder().AddUserSecrets<Program>().Build();var cs=new SqlConnectionStringBuilder(config.GetConnectionString("Wusool"));Assert.Equal("Wusool_Dev",cs.InitialCatalog);Assert.True(cs.IntegratedSecurity);cs.InitialCatalog=name;await using var connection=new SqlConnection(cs.ConnectionString);await connection.OpenAsync();await UserPortalFinalDatabase.Guard(connection,name);var ledger=new SqlFixtureLedger(Path.Combine(folder,"fixtures-"+Guid.NewGuid().ToString("N")+".json"));await ledger.Initialize(connection);ProfileSqliteFixture? f=null;Process? browser=null;bool passed=false;
  try{
   f=new ProfileSqliteFixture(browser:true,hostingPort:7297,accounts:true,sqlTestDatabase:name,fixtureJournal:ledger);var account=await f.Account();var start=new ProcessStartInfo("node"){WorkingDirectory=root.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/user-razor-mvc/support-prg-browser.cjs");start.Environment["NODE_USE_SYSTEM_CA"]="1";browser=Process.Start(start)!;await browser.StandardInput.WriteLineAsync(JsonSerializer.Serialize(account));await browser.StandardInput.FlushAsync();var error=browser.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));
   while(await browser.StandardOutput.ReadLineAsync(timeout.Token) is {} line){if(line=="PASS")passed=true;else if(line.StartsWith("VERIFY:",StringComparison.Ordinal)&&Guid.TryParse(line[7..],out var id)){using var scope=f.Factory.Services.CreateScope();var requests=await scope.ServiceProvider.GetRequiredService<Wusool.Application.Communication.ISupportRequests>().GetAsync(account.Id,id,default);Assert.NotNull(requests);await browser.StandardInput.WriteLineAsync("VERIFIED");await browser.StandardInput.FlushAsync();}}
   await browser.WaitForExitAsync(timeout.Token);_=await error;Assert.True(browser.ExitCode==0&&passed,"See support-prg-browser-results.json; no secrets or fake successful responses.");
  }
  finally{if(browser is {HasExited:false}){browser.Kill(true);await browser.WaitForExitAsync();}browser?.Dispose();try{f?.Dispose();}finally{await ledger.Cleanup(connection);}await File.WriteAllTextAsync(Path.Combine(folder,"results.json"),JsonSerializer.Serialize(new{passed,cleanupSucceeded=ledger.CleanupSucceeded,database=name,productionDatabaseNotWritten=true},new JsonSerializerOptions{WriteIndented=true}));}
 }
}
