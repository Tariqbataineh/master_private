using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
namespace Wusool.IntegrationTests;
public sealed class AiRuntimeSqlTests
{
 [OrganizationSqlFact]public async Task OwnedSqlClone_QrAndFloorEvidence_ExactCleanup()
 {
  var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null&&!File.Exists(Path.Combine(d.FullName,"Wusool.slnx")))d=d.Parent;var dir=Path.Combine(d!.FullName,"compatibility/ai-runtime-final");using var journal=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(dir,"database-journal.json")));Assert.True(journal.RootElement.GetProperty("Ready").GetBoolean());foreach(var prior in Directory.GetFiles(dir,"fixtures-*.json")){using var j=JsonDocument.Parse(await File.ReadAllTextAsync(prior));Assert.True(j.RootElement.GetProperty("cleanupSucceeded").GetBoolean());}
  var config=new ConfigurationBuilder().AddUserSecrets<Program>().Build();var cs=new SqlConnectionStringBuilder(config.GetConnectionString("Wusool"));Assert.Equal("Wusool_Dev",cs.InitialCatalog);Assert.True(cs.IntegratedSecurity);cs.InitialCatalog=journal.RootElement.GetProperty("TemporaryDatabase").GetString()!;await using var sql=new SqlConnection(cs.ConnectionString);await sql.OpenAsync();await UserPortalFinalDatabase.Guard(sql,cs.InitialCatalog);var ledger=new SqlFixtureLedger(Path.Combine(dir,"fixtures-"+Guid.NewGuid().ToString("N")+".json"));await ledger.Initialize(sql);var passed=false;var previouslyVerified=File.Exists(Path.Combine(dir,"sql-results.json"))&&JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(dir,"sql-results.json"))).RootElement.GetProperty("passed").GetBoolean();
  try{AiBookingIntegrationTests.FixtureFactory.Value=()=>new ProfileSqliteFixture(sqlTestDatabase:cs.InitialCatalog,fixtureJournal:ledger);if(!previouslyVerified){await new AiBookingIntegrationTests().QrLease_Route_Stop_Rescan_Closure_EnforcesSqlStateWithoutOllama();await new AiRuntimeFinalTests().ThirteenFloorCriteria_IndependentReview_StairsAndInvalidation();}if(Environment.GetEnvironmentVariable("WUSOOL_AI_SQL_SCOPE")=="floor-transaction")await new AiRuntimeFinalTests().ThirteenFloorCriteria_IndependentReview_StairsAndInvalidation();else await new AiQrReceptionTests().ActualCompanyQrVerification_Receive_Lease_AndClosure();passed=true;}
  finally{AiBookingIntegrationTests.FixtureFactory.Value=null;await ledger.Cleanup(sql);await File.WriteAllTextAsync(Path.Combine(dir,"sql-results.json"),JsonSerializer.Serialize(new{passed,previouslyVerifiedQrAndFloorEvidence=previouslyVerified,actualCompanyQrExecuted=Environment.GetEnvironmentVariable("WUSOOL_AI_SQL_SCOPE")!="floor-transaction",cleanupSucceeded=ledger.CleanupSucceeded,originalDatabaseWritten=false},new JsonSerializerOptions{WriteIndented=true}));}
 }
}
