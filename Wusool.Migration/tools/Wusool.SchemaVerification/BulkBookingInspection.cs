using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.Text.Json;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Catalog;

internal static class BulkBookingInspection
{
 public static async Task Run()
 {
  var config=new ConfigurationBuilder().AddUserSecrets("wusool-migration-foundation-web").Build();var cs=config.GetConnectionString("Wusool")!;var parsed=new SqlConnectionStringBuilder(cs);
  if(parsed.InitialCatalog!="Wusool_Dev"||!parsed.IntegratedSecurity)throw new InvalidOperationException("Unexpected target");
  await using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(cs).Options,new(true));await db.Database.OpenConnectionAsync();
  await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')),DB_NAME(),(SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)";await using var r=await cmd.ExecuteReaderAsync();if(!await r.ReadAsync()||r.GetString(0)!="DESKTOP-D59CRII"||r.GetString(1)!="Wusool_Dev"||r.GetInt32(2)!=136)throw new InvalidOperationException("Target guard failed");}
  var service=new BulkBookingActivation(db,TimeProvider.System);
  var all=await service.PreviewAsync("all",default,true);var published=await service.PreviewAsync("published",default,true);var withServices=await service.PreviewAsync("published-services",default,true);
  object Summary(BulkBookingPreview p)=>new{p.Scope,p.Branches,p.Services,p.CanApply,p.ExcludedBranches,proposedBookingGrants=p.Grants.Count,blockers=p.Items.SelectMany(i=>i.Blockers).GroupBy(c=>c).ToDictionary(g=>g.Key,g=>g.Count())};
  var path=Path.GetFullPath("artifacts/bulk-booking/current-readiness.json");Directory.CreateDirectory(Path.GetDirectoryName(path)!);await File.WriteAllTextAsync(path,JsonSerializer.Serialize(new{readOnly=true,all,published,withServices},new JsonSerializerOptions{WriteIndented=true}));
  Console.WriteLine(JsonSerializer.Serialize(new{readOnly=true,all=Summary(all),published=Summary(published),withServices=Summary(withServices)}));
 }
}
