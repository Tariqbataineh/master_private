using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
namespace Wusool.IntegrationTests;
public sealed class UserFixtureRecoveryTests
{
 [UserFinalSqlFact]public async Task RecoverOnlyInterruptedExactManifest_WithoutProvisioning(){
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;var folder=Path.Combine(root!.FullName,"compatibility/user-portal-final");using var prep=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"database-journal.json")));var name=prep.RootElement.GetProperty("TemporaryDatabase").GetString()!;
  var cfg=new ConfigurationBuilder().AddUserSecrets<Program>().Build();var cs=new SqlConnectionStringBuilder(cfg.GetConnectionString("Wusool"));Assert.Equal("Wusool_Dev",cs.InitialCatalog);Assert.True(cs.IntegratedSecurity);cs.InitialCatalog=name;await using var c=new SqlConnection(cs.ConnectionString);await c.OpenAsync();await UserPortalFinalDatabase.Guard(c,name);int recovered=0;
  foreach(var file in Directory.GetFiles(folder,"fixtures-*.json")){using var j=JsonDocument.Parse(await File.ReadAllTextAsync(file));if(j.RootElement.GetProperty("cleanupSucceeded").GetBoolean())continue;await new SqlFixtureLedger(file).RecoverExactManifest(c);recovered++;}
  await File.WriteAllTextAsync(Path.Combine(folder,"interruption-recovery.json"),JsonSerializer.Serialize(new{recovered,provisionedAccounts=0,exactCleanupVerified=true,database=name}));
 }
}
