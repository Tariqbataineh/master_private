using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Schema.Catalog;

internal static class Cutover136
{
 const string Connection="Server=DESKTOP-D59CRII;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool136.CutoverVerification";
 public static async Task Run(string manifestPath,string approval)
 {
  if(string.IsNullOrWhiteSpace(approval))throw new ArgumentException("Owner authorization required");
  using var manifest=JsonDocument.Parse(await File.ReadAllTextAsync(manifestPath));var b=manifest.RootElement;
  var file=b.GetProperty("path").GetString()!;
  if(b.GetProperty("target").GetString()!="DESKTOP-D59CRII/Wusool_Dev"||!b.GetProperty("verifyOnlyChecksumPassed").GetBoolean()||!b.GetProperty("clientFileHashVerified").GetBoolean())throw new InvalidOperationException("Verified original database backup required");
  using(var input=File.OpenRead(file))if(Convert.ToHexString(SHA256.HashData(input))!=b.GetProperty("sha256").GetString())throw new InvalidOperationException("Backup hash mismatch");
  await using var deployment=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(Connection).Options);
  await deployment.Database.OpenConnectionAsync();var conn=deployment.Database.GetDbConnection();
  await using(var verify=conn.CreateCommand()){verify.CommandTimeout=120;verify.CommandText="RESTORE VERIFYONLY FROM DISK=@file WITH CHECKSUM";var p=verify.CreateParameter();p.ParameterName="@file";p.Value=file;verify.Parameters.Add(p);await verify.ExecuteNonQueryAsync();}
  await using var tx=await deployment.Database.BeginTransactionAsync(IsolationLevel.Serializable);
  await deployment.Database.ExecuteSqlRawAsync("SET LOCK_TIMEOUT 10000; SET XACT_ABORT ON; SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET ARITHABORT ON; SET CONCAT_NULL_YIELDS_NULL ON; SET NUMERIC_ROUNDABORT OFF;");
  await deployment.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'Wusool136:Deployment',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000; IF @r<0 THROW 51136,N'Deployment lock unavailable',1;");
  // Lock both old and canonical storage; no quiet-window assumption or forced disconnection.
  var names=new List<string>();
  await using(var cmd=conn.CreateCommand()){cmd.Transaction=tx.GetDbTransaction();cmd.CommandText="SELECT name FROM sys.tables WHERE is_ms_shipped=0 ORDER BY name";await using var r=await cmd.ExecuteReaderAsync();while(await r.ReadAsync())names.Add(r.GetString(0));}
  if(names.Count!=156)throw new InvalidOperationException("Expected 156-table expanded state");
  foreach(var name in names){var lockSql="SELECT COUNT_BIG(*) FROM dbo.["+name.Replace("]","]]")+"] WITH(TABLOCKX,HOLDLOCK)";await deployment.Database.ExecuteSqlRawAsync(lockSql);}
  await deployment.Database.ExecuteSqlInterpolatedAsync($"EXEC sys.sp_set_session_context @key=N'Wusool136.ApprovalReference',@value={approval};");
  await deployment.Database.ExecuteSqlRawAsync("EXEC sys.sp_set_session_context @key=N'Wusool136.BackupVerified',@value=1; EXEC sys.sp_set_session_context @key=N'Wusool136.MaintenanceActive',@value=1; EXEC sys.sp_set_session_context @key=N'Wusool136.ConstraintCutoverApproved',@value=1;");
  await using(var state=conn.CreateCommand())
  {
   state.Transaction=tx.GetDbTransaction();state.CommandText="SELECT COUNT(*) FROM sys.extended_properties WHERE class=0 AND name=N'Wusool.Architecture136' AND CONVERT(nvarchar(100),value)=N'compatibility-ready'";
   if(Convert.ToInt32(await state.ExecuteScalarAsync())==0)
   {
    await deployment.Database.ExecuteSqlRawAsync(Consolidation136Sql.Read("40-reconcile.sql"));
    await deployment.Database.ExecuteSqlRawAsync(Consolidation136Sql.Read("50-cutover.REQUIRES-APPROVAL.sql"));
   }
  }
  var counter=new ReaderCounter();
  await using(var runtime=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(conn).AddInterceptors(counter).Options,new(true)))
  {
   await runtime.Database.UseTransactionAsync(tx.GetDbTransaction());
   var results=new List<object>();
   foreach(var entity in runtime.Model.GetEntityTypes().Where(e=>!e.IsOwned()&&!e.HasSharedClrType))
   {
    foreach(var size in entity.GetViewName()?.StartsWith("v136_")==true?new[]{1,10,100}:new[]{1})
    {
     counter.Readers=0;
     var rows=await (Task<int>)typeof(Cutover136).GetMethod(nameof(Read),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(entity.ClrType).Invoke(null,new object[]{runtime,entity,size})!;
     if(counter.Readers!=1)throw new InvalidOperationException("Unbounded query count: "+entity.Name);
     results.Add(new{entity=entity.Name,size,rows,commands=counter.Readers});
    }
   }
   await File.WriteAllTextAsync("artifacts/database-architecture-audit/implementation-136/provider-reads.json",JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
  }
  await using(var check=conn.CreateCommand()){check.Transaction=tx.GetDbTransaction();check.CommandText="SELECT COUNT(*) FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1";if(Convert.ToInt32(await check.ExecuteScalarAsync())!=0)throw new InvalidOperationException("Untrusted FK");}
  await tx.CommitAsync();
  // Independent contexts and committed transactions prove SQL persistence and optimistic concurrency.
  WusoolDbContext Open()=>new(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(Connection).Options,new(true));
  var id=Guid.NewGuid();
  try
  {
   await using(var db=Open()){db.Add(new AccessibilityFeature{Id=id,Code="verify136-"+id.ToString("N"),Name="Migration verification",CreatedAt=DateTimeOffset.UtcNow,UpdatedAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync();}
   await using var stale=Open();var old=await stale.Set<AccessibilityFeature>().SingleAsync(x=>x.Id==id);
   await using(var db=Open()){var row=await db.Set<AccessibilityFeature>().SingleAsync(x=>x.Id==id);row.Name="Persistence confirmed";await db.SaveChangesAsync();}
   old.Name="Stale write must fail";var rejected=false;try{await stale.SaveChangesAsync();}catch(DbUpdateConcurrencyException){rejected=true;}
   if(!rejected)throw new InvalidOperationException("Stale write accepted");
   await using(var db=Open()){var row=await db.Set<AccessibilityFeature>().SingleAsync(x=>x.Id==id);if(row.Name!="Persistence confirmed")throw new InvalidOperationException("Committed update did not persist");db.Remove(row);await db.SaveChangesAsync();}
   await using(var db=Open())if(await db.Set<AccessibilityFeature>().AnyAsync(x=>x.Id==id))throw new InvalidOperationException("Delete did not persist");
  }
  finally
  {
   await using var cleanup=Open();var row=await cleanup.Set<AccessibilityFeature>().SingleOrDefaultAsync(x=>x.Id==id);if(row!=null){cleanup.Remove(row);await cleanup.SaveChangesAsync();}
  }
  await File.WriteAllTextAsync("artifacts/database-architecture-audit/implementation-136/cutover-result.json",JsonSerializer.Serialize(new{status="SQL_COMPATIBILITY_CUTOVER_VERIFIED",physicalTables=156,legacyTablesRetained=20,sqlPersistence=true,staleWriteRejected=true,backupRestoreRehearsed=false,backupSha256=b.GetProperty("sha256").GetString(),verifiedUtc=DateTimeOffset.UtcNow},new JsonSerializerOptions{WriteIndented=true}));
  Console.WriteLine("PASS: SQL cutover; bounded eager reads; committed insert/read/update/delete and stale-write rejection. 156 tables; no legacy drops.");
 }
 static async Task<int> Read<T>(WusoolDbContext db,IEntityType entity,int size) where T:class
 {
  IQueryable<T> q=db.Set<T>().AsNoTracking();
  foreach(var navigation in entity.GetNavigations())q=q.Include(navigation.Name);
  // Deterministic bounded eager materialization, including collections in one SQL command.
  var key=entity.FindPrimaryKey()!.Properties.First();
  var ordered=(IQueryable<T>)typeof(Cutover136).GetMethod(nameof(Order),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(typeof(T),key.ClrType).Invoke(null,new object[]{q,key.Name})!;
  return (await ordered.Take(size).AsSingleQuery().ToListAsync()).Count;
 }
 static IQueryable<T> Order<T,TKey>(IQueryable<T> q,string key) where T:class=>q.OrderBy(x=>EF.Property<TKey>(x,key));
 sealed class ReaderCounter:DbCommandInterceptor
 {
  public int Readers;
  public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default){Readers++;return ValueTask.FromResult(result);}
 }
}


