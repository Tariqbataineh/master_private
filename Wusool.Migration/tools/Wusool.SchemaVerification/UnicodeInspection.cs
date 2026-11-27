using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;
using System.Text.Json;

internal static class UnicodeInspection
{
 public static async Task Run()
 {
  var config=new ConfigurationBuilder().AddUserSecrets("wusool-migration-foundation-web").Build();
  var cs=config.GetConnectionString("Wusool")??throw new InvalidOperationException("Connection missing");
  var target=new SqlConnectionStringBuilder(cs);
  if(target.InitialCatalog!="Wusool_Dev"||!target.IntegratedSecurity||!new[]{"DESKTOP-D59CRII",".","localhost","(local)"}.Contains(target.DataSource,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("Unapproved target");
  await using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(cs).Options,new(false,FinalModelOnly:true));
  await db.Database.OpenConnectionAsync();
  await using(var guard=db.Database.GetDbConnection().CreateCommand())
  {
   guard.CommandText="SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')),DB_NAME(),(SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)";
   await using var r=await guard.ExecuteReaderAsync();
   if(!await r.ReadAsync()||r.GetString(0)!="DESKTOP-D59CRII"||r.GetString(1)!="Wusool_Dev"||r.GetInt32(2)!=136)throw new InvalidOperationException("Live target guard failed");
  }
  var id=Guid.Parse("99fe3df1-839e-51fb-af1b-2a0ffa4ceb2d");
  var expected="\u0628\u0646\u0643 \u0627\u0644\u0627\u062a\u062d\u0627\u062f";
  var name=await db.Set<Organization>().AsNoTracking().Where(x=>x.Id==id).Select(x=>x.Name).SingleAsync();
  if(name!=expected)throw new InvalidOperationException("Corrected catalog EF read differs");
  var reader=new Wusool.Infrastructure.Catalog.CatalogReader(db);
  var catalog=await reader.OrganizationsAsync(1,100,default);
  var json=JsonSerializer.Serialize(catalog,new JsonSerializerOptions(JsonSerializerDefaults.Web));
  if(JsonSerializer.Deserialize<Wusool.Application.Catalog.CatalogPage<Wusool.Application.Catalog.PublicOrganization>>(json,new JsonSerializerOptions(JsonSerializerDefaults.Web)) is null || json.Contains("\u256a") || json.Contains("\u2518"))throw new InvalidOperationException("Real public catalog DTO serialization failed");
  // A real parameterized EF SQL write/read, entirely rolled back. No fixture account
  // or record is created, and no probe value is retained in the database.
  await using(var tx=await db.Database.BeginTransactionAsync())
  {
   var probe="\u0648\u0635\u0648\u0644 — WUSOOL \u0627\u0644\u0639\u0631\u0628\u064a\u0629 123";
   var changed=await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Organizations SET Name={probe} WHERE Id={id} AND Name={expected}");
   if(changed!=1)throw new InvalidOperationException("Probe target changed");
   var saved=await db.Set<Organization>().AsNoTracking().Where(x=>x.Id==id).Select(x=>x.Name).SingleAsync();
   if(saved!=probe||JsonSerializer.Deserialize<string>(JsonSerializer.Serialize(saved))!=probe)throw new InvalidOperationException("Unicode EF/JSON round trip failed");
   await tx.RollbackAsync();
  }
  if(await db.Set<Organization>().AsNoTracking().Where(x=>x.Id==id).Select(x=>x.Name).SingleAsync()!=expected)throw new InvalidOperationException("Rollback verification failed");
  Console.WriteLine("UNICODE_SQL_EF_PASS tables=136 correctedName=true publicCatalogDto=true parameterizedMixedLanguageRoundTrip=true jsonRoundTrip=true probeRolledBack=true");
 }
}
