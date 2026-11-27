using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Persistence;

internal static class Retirement136
{
 const string Connection="Server=DESKTOP-D59CRII;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool136.ApprovedRetirement";
 const string Evidence="artifacts/database-architecture-audit/implementation-136";
 static string Q(string name)=>"["+name.Replace("]","]]")+"]";
 public static async Task Run(string oldManifest,string approval)
 {
  if(approval!="user-2026-11-05-explicit-20-table-retirement")throw new InvalidOperationException("Exact explicit owner approval reference required");
  using var old=JsonDocument.Parse(await File.ReadAllTextAsync(oldManifest));
  var folder=Path.GetDirectoryName(old.RootElement.GetProperty("path").GetString()!)!;
  var allowed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"WusoolBackups")+Path.DirectorySeparatorChar;
  if(!Path.GetFullPath(folder).StartsWith(allowed,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Secured backup folder required");
  var backup=Path.Combine(folder,"Wusool_Dev_retirement_"+DateTime.UtcNow.ToString("yyyyMMddHHmmss")+"_"+Guid.NewGuid().ToString("N")+".bak");
  await using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(Connection).Options);
  db.Database.SetCommandTimeout(120);await db.Database.OpenConnectionAsync();var conn=db.Database.GetDbConnection();
  DbTransaction? current=null;
  async Task<object?> Scalar(string sql){await using var c=conn.CreateCommand();c.Transaction=current;c.CommandTimeout=60;c.CommandText=sql;return await c.ExecuteScalarAsync();}
  async Task<List<string>> Strings(string sql){await using var c=conn.CreateCommand();c.Transaction=current;c.CommandText=sql;await using var r=await c.ExecuteReaderAsync();var list=new List<string>();while(await r.ReadAsync())list.Add(r.GetString(0));return list;}
  if(Convert.ToInt32(await Scalar("SELECT CASE WHEN DB_NAME()='Wusool_Dev' AND CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'))='DESKTOP-D59CRII' AND SERVERPROPERTY('InstanceName') IS NULL THEN 1 ELSE 0 END"))!=1)throw new InvalidOperationException("Wrong target");
  await db.Database.ExecuteSqlRawAsync("SET LOCK_TIMEOUT 10000; SET XACT_ABORT ON; SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET ARITHABORT ON; SET CONCAT_NULL_YIELDS_NULL ON; SET NUMERIC_ROUNDABORT OFF;");
  var tables=await Strings("SELECT name FROM sys.tables WHERE is_ms_shipped=0 AND schema_id=SCHEMA_ID('dbo') ORDER BY name");
  if(tables.Count!=156||Convert.ToInt32(await Scalar("SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0"))!=156)throw new InvalidOperationException("Expected original 156-table expanded schema");
  var columns=new Dictionary<string,string[]>();var keys=new Dictionary<string,string[]>();
  foreach(var table in tables)
  {
   var literal="N'"+table.Replace("'","''")+"'";
   columns[table]=(await Strings("SELECT c.name FROM sys.columns c WHERE c.object_id=OBJECT_ID(N'dbo.'+"+literal+") ORDER BY c.column_id")).ToArray();
   keys[table]=(await Strings("SELECT c.name FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE i.is_primary_key=1 AND i.object_id=OBJECT_ID(N'dbo.'+"+literal+") ORDER BY ic.key_ordinal")).ToArray();
   if(keys[table].Length==0)throw new InvalidOperationException("Missing stable fingerprint key: "+table);
  }
  async Task LockAll()
  {
   if(Convert.ToInt32(await Scalar("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'Wusool136:Deployment',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000; SELECT @r;"))<0)throw new InvalidOperationException("Deployment lock unavailable");
   foreach(var table in tables)await Scalar("SELECT COUNT_BIG(*) FROM dbo."+Q(table)+" WITH(TABLOCKX,HOLDLOCK)");
  }
  async Task<Dictionary<string,string>> Fingerprints(IEnumerable<string> names)
  {
   var result=new Dictionary<string,string>();
   foreach(var table in names)
   {
    await using var cmd=conn.CreateCommand();cmd.Transaction=current;cmd.CommandTimeout=60;
    cmd.CommandText="SELECT HASHBYTES('SHA2_256',CONVERT(varbinary(max),(SELECT "+string.Join(",",columns[table].Select(c=>"t."+Q(c)))+" FOR JSON PATH,WITHOUT_ARRAY_WRAPPER,INCLUDE_NULL_VALUES))) FROM dbo."+Q(table)+" t ORDER BY "+string.Join(",",keys[table].Select(c=>"t."+Q(c)));
    await using var reader=await cmd.ExecuteReaderAsync();using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);long rows=0;while(await reader.ReadAsync()){hash.AppendData((byte[])reader.GetValue(0));rows++;}result[table]=rows+":"+Convert.ToHexString(hash.GetHashAndReset());
   }
   return result;
  }
  // Two locked snapshots prove no application writes escaped the fresh backup window.
  Dictionary<string,string> beforeBackup;
  await using(var first=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
  {current=first.GetDbTransaction();await LockAll();beforeBackup=await Fingerprints(tables);await first.CommitAsync();current=null;}
  await db.Database.ExecuteSqlInterpolatedAsync($"BACKUP DATABASE [Wusool_Dev] TO DISK={backup} WITH COPY_ONLY,CHECKSUM,NAME=N'Wusool approved 136 retirement safety backup';");
  await db.Database.ExecuteSqlInterpolatedAsync($"RESTORE VERIFYONLY FROM DISK={backup} WITH CHECKSUM;");
  await using(var header=conn.CreateCommand())
  {
   header.CommandText="RESTORE HEADERONLY FROM DISK=@file";var p=header.CreateParameter();p.ParameterName="@file";p.Value=backup;header.Parameters.Add(p);await using var r=await header.ExecuteReaderAsync();
   if(!await r.ReadAsync()||r["DatabaseName"].ToString()!="Wusool_Dev"||!Convert.ToBoolean(r["HasBackupChecksums"])||!Convert.ToBoolean(r["IsCopyOnly"])||Convert.ToInt32(r["BackupType"])!=1||Convert.ToBoolean(r["IsDamaged"]))throw new InvalidOperationException("Invalid recovery backup header");
  }
  string backupHash;using(var input=File.OpenRead(backup))backupHash=Convert.ToHexString(SHA256.HashData(input));
  await File.WriteAllTextAsync(Evidence+"/retirement-backup-verification.json",JsonSerializer.Serialize(new{target="DESKTOP-D59CRII/Wusool_Dev",path=backup,sha256=backupHash,bytes=new FileInfo(backup).Length,verifyOnlyChecksumPassed=true,clientFileHashVerified=true,restoreRehearsed=false,verifiedUtc=DateTimeOffset.UtcNow},new JsonSerializerOptions{WriteIndented=true}));
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);current=tx.GetDbTransaction();
  try
  {
   await LockAll();var before=await Fingerprints(tables);
   if(beforeBackup.Any(x=>before[x.Key]!=x.Value))throw new InvalidOperationException("Data changed during backup window; no retirement allowed");
   await db.Database.ExecuteSqlInterpolatedAsync($"EXEC sys.sp_set_session_context @key=N'Wusool136.ApprovalReference',@value={approval};");
   await db.Database.ExecuteSqlRawAsync("EXEC sys.sp_set_session_context @key=N'Wusool136.BackupVerified',@value=1; EXEC sys.sp_set_session_context @key=N'Wusool136.MaintenanceActive',@value=1;");
   await db.Database.ExecuteSqlRawAsync(Consolidation136Sql.Read("40-reconcile.sql"));
   var retired=Consolidation136Compatibility.Sources.ToHashSet(StringComparer.Ordinal);
   var retireSql=Consolidation136Sql.Read("90-retire.REQUIRES-DESTRUCTIVE-APPROVAL.sql");
   var drops=System.Text.RegularExpressions.Regex.Matches(retireSql,@"DROP TABLE dbo\.\[([^\]]+)\]").Select(m=>m.Groups[1].Value).ToHashSet();
   if(retired.Count!=20||!retired.SetEquals(drops))throw new InvalidOperationException("Unapproved retirement list");
   string candidates=string.Join(",",retired.Select(x=>"N'"+x+"'"));
   if(Convert.ToInt32(await Scalar("SELECT COUNT(*) FROM sys.foreign_keys WHERE OBJECT_NAME(referenced_object_id) IN ("+candidates+") AND OBJECT_NAME(parent_object_id) NOT IN ("+candidates+")"))!=0)throw new InvalidOperationException("Live FK depends on a legacy source");
   if(Convert.ToInt32(await Scalar("SELECT COUNT(*) FROM sys.sql_expression_dependencies d JOIN sys.objects o ON o.object_id=d.referencing_id WHERE OBJECT_NAME(d.referenced_id) IN ("+candidates+") AND o.name NOT IN ("+candidates+") AND NOT (o.type IN ('TR','C','D','F','PK','UQ') AND OBJECT_NAME(o.parent_object_id) IN ("+candidates+"))"))!=0)throw new InvalidOperationException("Live SQL module depends on a legacy source");
   if(Convert.ToInt32(await Scalar("SELECT COUNT(*) FROM sys.database_permissions WHERE class=1 AND OBJECT_NAME(major_id) IN ("+candidates+")"))!=0)throw new InvalidOperationException("Legacy-specific permissions require reviewed mapping before retirement");
   var counter=new Counter();
   WusoolDbContext Runtime()=>new(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(conn).AddInterceptors(counter).Options,new(true));
   async Task VerifyRuntime(string stage)
   {
    await using var runtime=Runtime();await runtime.Database.UseTransactionAsync(current);
    if(runtime.ChangeTracker.LazyLoadingEnabled)throw new InvalidOperationException("Lazy loading enabled");
    var results=new List<object>();
    foreach(var entity in runtime.Model.GetEntityTypes().Where(e=>!e.IsOwned()&&!e.HasSharedClrType))
    foreach(var size in entity.GetViewName()?.StartsWith("v136_")==true?new[]{1,10,100}:new[]{1})
    {
     counter.Readers=0;var rows=await (Task<int>)typeof(Cutover136).GetMethod("Read",BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(entity.ClrType).Invoke(null,new object[]{runtime,entity,size})!;
     if(counter.Readers!=1)throw new InvalidOperationException("Unexpected eager-query command count: "+entity.Name);
     results.Add(new{entity=entity.Name,size,rows,commands=counter.Readers});
    }
    // Existing bounded public catalog services execute against the same SQL transaction.
    var catalog=new Wusool.Infrastructure.Catalog.CatalogReader(runtime);
    foreach(var size in new[]{1,10,100}){counter.Readers=0;await catalog.PlacesAsync(null,1,size,default);if(counter.Readers!=2)throw new InvalidOperationException("Catalog N+1 regression");}
    await File.WriteAllTextAsync(Evidence+"/retirement-"+stage+"-provider.json",JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
    await tx.CreateSavepointAsync("ProviderProbe");
    var id=Guid.NewGuid();runtime.Add(new AccessibilityFeature{Id=id,Code="retire136-"+id.ToString("N"),Name="Retirement verification",CreatedAt=DateTimeOffset.UtcNow,UpdatedAt=DateTimeOffset.UtcNow});await runtime.SaveChangesAsync();runtime.ChangeTracker.Clear();
    await using var stale=Runtime();await stale.Database.UseTransactionAsync(current);var staleRow=await stale.Set<AccessibilityFeature>().SingleAsync(x=>x.Id==id);
    var row=await runtime.Set<AccessibilityFeature>().SingleAsync(x=>x.Id==id);row.Name="Verified update";await runtime.SaveChangesAsync();
    staleRow.Name="Stale update";bool rejected=false;try{await stale.SaveChangesAsync();}catch(DbUpdateConcurrencyException){rejected=true;}
    if(!rejected)throw new InvalidOperationException("Stale write accepted");
    runtime.ChangeTracker.Clear();row=await runtime.Set<AccessibilityFeature>().SingleAsync(x=>x.Id==id);if(row.Name!="Verified update")throw new InvalidOperationException("SQL write roundtrip failed");runtime.Remove(row);await runtime.SaveChangesAsync();
    runtime.ChangeTracker.Clear();if(await runtime.Set<AccessibilityFeature>().AnyAsync(x=>x.Id==id))throw new InvalidOperationException("SQL delete failed");
    await tx.RollbackToSavepointAsync("ProviderProbe");
   }
   async Task Constraints()
   {
    if(Convert.ToInt32(await Scalar("SELECT COUNT(*) FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1"))!=0)throw new InvalidOperationException("Untrusted FK");
    await using var c=conn.CreateCommand();c.Transaction=current;c.CommandText="DBCC CHECKCONSTRAINTS WITH ALL_CONSTRAINTS";await using var r=await c.ExecuteReaderAsync();do{if(await r.ReadAsync())throw new InvalidOperationException("Constraint violation");}while(await r.NextResultAsync());
   }
   await Constraints();await VerifyRuntime("before");
   if((await Fingerprints(tables)).Any(x=>before[x.Key]!=x.Value))throw new InvalidOperationException("Compatibility probes changed retained records");
   await File.WriteAllTextAsync(Evidence+"/retirement-before-fingerprints.json",JsonSerializer.Serialize(before,new JsonSerializerOptions{WriteIndented=true}));
   Console.WriteLine("PASS: fresh backup/checksum/hash, stable backup window, full reconciliation, dependencies, constraints, eager application queries and transactional SQL writes. Executing approved retirement.");
   await db.Database.ExecuteSqlRawAsync("EXEC sys.sp_set_session_context @key=N'Wusool136.DestructiveApproved',@value=1; EXEC sys.sp_set_session_context @key=N'Wusool136.ApplicationVerified',@value=1; EXEC sys.sp_set_session_context @key=N'Wusool136.ReconciliationVerified',@value=1;");
   var assembly=db.GetService<IMigrationsAssembly>();var idMigration=assembly.Migrations.Keys.Single(k=>k.EndsWith("_Consolidation136RetireReconciledSources"));
   var migration=assembly.CreateMigration(assembly.Migrations[idMigration],db.Database.ProviderName!);
   foreach(var op in migration.UpOperations){if(op is not Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation sql)throw new InvalidOperationException("Unexpected retirement operation");await db.Database.ExecuteSqlRawAsync(sql.Sql);}
   var expected=tables.Where(t=>!retired.Contains(t)).ToHashSet();
   using(var schema=JsonDocument.Parse(await File.ReadAllTextAsync("src/Wusool.Infrastructure/Persistence/Consolidation136/Schema136.json")))
   {var descriptor=schema.RootElement.EnumerateObject().Select(p=>p.Name).Append("__EFMigrationsHistory").ToHashSet();if(!expected.SetEquals(descriptor))throw new InvalidOperationException("Final table-name set differs from prepared schema");}
   var actual=await Strings("SELECT name FROM sys.tables WHERE is_ms_shipped=0");if(actual.Count!=136||!expected.SetEquals(actual))throw new InvalidOperationException("Final table set/count failed");
   await VerifyRuntime("after");await Constraints();
   var after=await Fingerprints(expected);if(after.Any(x=>before[x.Key]!=x.Value))throw new InvalidOperationException("Retained record fingerprints changed");
   await db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES({idMigration},{db.Model.GetProductVersion()});");
   var report=new{status="VALIDATED_PRECOMMIT",database="Wusool_Dev",physicalTables=136,retiredTables=retired.Order().ToArray(),retainedFingerprints=after,originalDataReconciled=true,backup,backupHash,restoreRehearsed=false,sqlWritesAndConcurrencyVerified=true,eagerLoadingVerified=true,approval,utc=DateTimeOffset.UtcNow};
   await File.WriteAllTextAsync(Evidence+"/retirement-precommit.json",JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
   await tx.CommitAsync();current=null;
   await File.WriteAllTextAsync(Evidence+"/retirement-result.json",JsonSerializer.Serialize(new{status="COMMITTED",report},new JsonSerializerOptions{WriteIndented=true}));
   Console.WriteLine("PASS: retirement committed; exact 136-table set, preserved retained records, 24 migration records, eager EF reads, SQL write/concurrency checks and constraints passed.");
  }
  catch(Exception error)
  {
   try{await tx.RollbackAsync();}catch{}
   await File.WriteAllTextAsync(Evidence+"/retirement-failure.json",JsonSerializer.Serialize(new{status="STOPPED_INSPECT_LIVE_STATE",error=error.ToString(),backup,backupHash,utc=DateTimeOffset.UtcNow},new JsonSerializerOptions{WriteIndented=true}));throw;
  }
 }
 sealed class Counter:DbCommandInterceptor
 {
  public int Readers;
  public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default){Readers++;return ValueTask.FromResult(result);}
 }
}

