using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Persistence;

internal static class Final136Verification
{
 const string Connection="Server=DESKTOP-D59CRII;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool136.FinalVerification";
 public static async Task Run()
 {
  WusoolDbContext Open()=>new(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(Connection).Options,new(true));
  await using(var db=Open())
  {
   await db.Database.OpenConnectionAsync();await using var cmd=db.Database.GetDbConnection().CreateCommand();
   cmd.CommandText="SELECT CASE WHEN DB_NAME()='Wusool_Dev' AND (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)=136 AND (SELECT COUNT(*) FROM dbo.__EFMigrationsHistory)=24 AND NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1) THEN 1 ELSE 0 END";
   if(Convert.ToInt32(await cmd.ExecuteScalarAsync())!=1)throw new InvalidOperationException("Final committed database state failed");
   if((await db.Database.GetPendingMigrationsAsync()).Any())throw new InvalidOperationException("Pending migrations after retirement");
  }
  using(var physical=new WusoolDbContextFactory().CreateDbContext(["--136-final"]))
   if(physical.Database.HasPendingModelChanges())throw new InvalidOperationException("Final physical model/snapshot drift");
  var id=Guid.NewGuid();
  try
  {
   await using(var db=Open()){db.Add(new AccessibilityFeature{Id=id,Code="final136-"+id.ToString("N"),Name="Committed SQL probe",CreatedAt=DateTimeOffset.UtcNow,UpdatedAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync();}
   await using var stale=Open();var old=await stale.Set<AccessibilityFeature>().SingleAsync(x=>x.Id==id);
   await using(var db=Open()){var row=await db.Set<AccessibilityFeature>().SingleAsync(x=>x.Id==id);row.Name="Committed update";await db.SaveChangesAsync();}
   old.Name="Rejected stale update";bool rejected=false;try{await stale.SaveChangesAsync();}catch(DbUpdateConcurrencyException){rejected=true;}
   if(!rejected)throw new InvalidOperationException("Committed stale-write test failed");
   await using(var db=Open()){var row=await db.Set<AccessibilityFeature>().SingleAsync(x=>x.Id==id);if(row.Name!="Committed update")throw new InvalidOperationException("SQL update did not persist");db.Remove(row);await db.SaveChangesAsync();}
   await using(var db=Open())if(await db.Set<AccessibilityFeature>().AnyAsync(x=>x.Id==id))throw new InvalidOperationException("SQL delete did not persist");
  }
  finally
  {
   await using var db=Open();var row=await db.Set<AccessibilityFeature>().SingleOrDefaultAsync(x=>x.Id==id);if(row!=null){db.Remove(row);await db.SaveChangesAsync();}
  }
  await File.WriteAllTextAsync("artifacts/database-architecture-audit/implementation-136/final-committed-verification.json",JsonSerializer.Serialize(new{status="PASS",database="Wusool_Dev",physicalTables=136,appliedMigrations=24,pendingMigrations=0,finalPhysicalSnapshotMatches=true,committedSqlInsertReadUpdateDelete=true,staleWriteRejected=true,probeCleanedUp=true,utc=DateTimeOffset.UtcNow},new JsonSerializerOptions{WriteIndented=true}));
  Console.WriteLine("PASS: fresh connections confirm 136 tables, 24 migrations, no pending migrations/model drift, committed EF SQL persistence and stale-write rejection; probe cleaned up.");
 }
}
