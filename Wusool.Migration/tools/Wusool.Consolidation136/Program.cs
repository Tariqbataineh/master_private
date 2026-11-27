using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Wusool.Infrastructure.Persistence;

if(args.Length==1&&args[0]=="verify-final") { await Final136Verification.Run(); return; }
if(args.Length==3&&args[0]=="retire-approved") { await Retirement136.Run(args[1],args[2]); return; }
if(args.Length==3&&args[0]=="cutover") { await Cutover136.Run(args[1],args[2]); return; }
if(args.Length!=3||args[0]!="expand")throw new ArgumentException("Usage: expand|cutover|retire-approved <backup-manifest.json> <owner-approval-reference>, or verify-final. Retirement requires the explicit owner approval reference.");
var evidence=Path.GetFullPath("artifacts/database-architecture-audit/implementation-136");Directory.CreateDirectory(evidence);
using var manifest=JsonDocument.Parse(File.ReadAllText(args[1]));var backup=manifest.RootElement;
if(backup.GetProperty("target").GetString()!="DESKTOP-D59CRII/Wusool_Dev"||!backup.GetProperty("verifyOnlyChecksumPassed").GetBoolean()||!backup.GetProperty("clientFileHashVerified").GetBoolean())throw new InvalidOperationException("Verified backup manifest required.");
var file=Path.GetFullPath(backup.GetProperty("path").GetString()!);var backupRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"WusoolBackups")+Path.DirectorySeparatorChar;
if(!file.StartsWith(backupRoot,StringComparison.OrdinalIgnoreCase)||Path.GetExtension(file)!=".bak")throw new InvalidOperationException("Only the secured owner backup directory is permitted.");
using(var input=File.OpenRead(file))if(Convert.ToHexString(SHA256.HashData(input))!=backup.GetProperty("sha256").GetString())throw new InvalidOperationException("Backup file hash mismatch.");
if(string.IsNullOrWhiteSpace(args[2])||args[2].Length>200)throw new ArgumentException("Explicit owner approval reference required.");
await using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer("Server=DESKTOP-D59CRII;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool136.AdditiveDeployment").Options);
db.Database.SetCommandTimeout(60);await db.Database.OpenConnectionAsync();
var connection=db.Database.GetDbConnection();
async Task<object?> Scalar(string sql,DbTransaction? transaction=null)
{await using var c=connection.CreateCommand();c.CommandTimeout=60;c.CommandText=sql;c.Transaction=transaction;return await c.ExecuteScalarAsync();}
if(Convert.ToInt32(await Scalar("SELECT CASE WHEN DB_NAME()='Wusool_Dev' AND CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'))='DESKTOP-D59CRII' AND SERVERPROPERTY('InstanceName') IS NULL THEN 1 ELSE 0 END"))!=1)throw new InvalidOperationException("Wrong target.");
await using(var verify=connection.CreateCommand())
{
 verify.CommandText="RESTORE VERIFYONLY FROM DISK=@file WITH CHECKSUM";verify.CommandTimeout=120;var p=verify.CreateParameter();p.ParameterName="@file";p.Value=file;verify.Parameters.Add(p);await verify.ExecuteNonQueryAsync();
}
var assembly=db.GetService<IMigrationsAssembly>();var approved=assembly.Migrations.Keys.Where(k=>k.EndsWith("_OutdoorTicketLiveTracking")||k.EndsWith("_StripeSandboxCheckoutAttempts")||k.EndsWith("_Consolidation136ExpandAndReconcile")).Order().ToArray();
if(approved.Length!=3)throw new InvalidOperationException("Expected exact three additive migrations; retirement is never selected.");
using var baseline=JsonDocument.Parse(File.ReadAllText("artifacts/database-architecture-audit/phase-b-readonly/schema.json"));
var originalTables=baseline.RootElement.GetProperty("tables").EnumerateArray().Select(t=>t.GetProperty("name").GetString()!).Order().ToArray();
if(originalTables.Length!=149)throw new InvalidOperationException("Original 149-table evidence required.");
var originalColumns=baseline.RootElement.GetProperty("columns").EnumerateArray().GroupBy(c=>c.GetProperty("table").GetString()!).ToDictionary(g=>g.Key,g=>g.OrderBy(c=>c.GetProperty("column_id").GetInt32()).Select(c=>c.GetProperty("name").GetString()!).ToArray());
var keys=baseline.RootElement.GetProperty("indexes").EnumerateArray().Where(i=>i.GetProperty("is_primary_key").GetBoolean()).ToDictionary(i=>i.GetProperty("table").GetString()!,i=>i.GetProperty("name").GetString()!);
var pkColumns=baseline.RootElement.GetProperty("index_columns").EnumerateArray().Where(i=>i.GetProperty("key_ordinal").GetInt32()>0).GroupBy(i=>i.GetProperty("table").GetString()!).ToDictionary(g=>g.Key,g=>g.Where(i=>i.GetProperty("index").GetString()==keys[g.Key]).OrderBy(i=>i.GetProperty("key_ordinal").GetInt32()).Select(i=>i.GetProperty("column").GetString()!).ToArray());
string Q(string name)=>"["+name.Replace("]","]]")+"]";
await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);var sqlTx=tx.GetDbTransaction();
try
{
 await db.Database.ExecuteSqlRawAsync("SET LOCK_TIMEOUT 10000; SET XACT_ABORT ON; SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET ARITHABORT ON; SET CONCAT_NULL_YIELDS_NULL ON; SET NUMERIC_ROUNDABORT OFF;");
 if(Convert.ToInt32(await Scalar("DECLARE @r int;EXEC @r=sys.sp_getapplock @Resource=N'Wusool136:Deployment',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;SELECT @r;",sqlTx))<0)throw new InvalidOperationException("Deployment lock unavailable.");
 var count=Convert.ToInt32(await Scalar("SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0",sqlTx));
 if(count is not (149 or 151 or 156))throw new InvalidOperationException("Unexpected physical table count.");
 // Real bounded maintenance exclusion: all original tables are locked, not a boolean assumption.
 foreach(var table in originalTables)await Scalar($"SELECT COUNT_BIG(*) FROM dbo.{Q(table)} WITH(TABLOCKX,HOLDLOCK)",sqlTx);
 async Task<Dictionary<string,(long Rows,string Hash)>> Fingerprints()
 {
  var result=new Dictionary<string,(long,string)>();
  foreach(var table in originalTables)
  {
   var columns=string.Join(",",originalColumns[table].Select(c=>"t."+Q(c)));var order=string.Join(",",pkColumns[table].Select(c=>"t."+Q(c)));
   // Newly recorded migration IDs are the only allowed history additions. Original history rows must remain byte-equivalent.
   var where=table=="__EFMigrationsHistory"?" WHERE t.MigrationId NOT IN ("+string.Join(",",approved.Select(id=>"N'"+id.Replace("'","''")+"'"))+")":"";
   await using var cmd=connection.CreateCommand();cmd.Transaction=sqlTx;cmd.CommandTimeout=60;cmd.CommandText=$"SELECT HASHBYTES('SHA2_256',CONVERT(varbinary(max),(SELECT {columns} FOR JSON PATH,WITHOUT_ARRAY_WRAPPER,INCLUDE_NULL_VALUES))) FROM dbo.{Q(table)} t{where} ORDER BY {order}";
   await using var reader=await cmd.ExecuteReaderAsync();using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);long rows=0;
   while(await reader.ReadAsync()){hash.AppendData((byte[])reader.GetValue(0));rows++;}result[table]=(rows,Convert.ToHexString(hash.GetHashAndReset()));
  }
  return result;
 }
 var before=await Fingerprints();
 await File.WriteAllTextAsync(Path.Combine(evidence,"attempt-before-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff")+".json"),JsonSerializer.Serialize(before.Select(x=>new{table=x.Key,rows=x.Value.Rows,sha256=x.Value.Hash})));
 await db.Database.ExecuteSqlInterpolatedAsync($"EXEC sys.sp_set_session_context @key=N'Wusool136.BackupVerified',@value={1};");
 await db.Database.ExecuteSqlInterpolatedAsync($"EXEC sys.sp_set_session_context @key=N'Wusool136.MaintenanceActive',@value={1};");
 await db.Database.ExecuteSqlInterpolatedAsync($"EXEC sys.sp_set_session_context @key=N'Wusool136.ApprovalReference',@value={args[2]};");
 var applied=(await db.Database.GetAppliedMigrationsAsync()).ToHashSet();
 foreach(var id in approved)
 {
  if(applied.Contains(id))continue;
  var migration=assembly.CreateMigration(assembly.Migrations[id],db.Database.ProviderName!);
  var commands=db.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations,db.GetService<IModelRuntimeInitializer>().Initialize(migration.TargetModel,designTime:true));
  foreach(var command in commands)
  {
   if(command.TransactionSuppressed)throw new InvalidOperationException("Nontransactional operation refused.");
   await db.Database.ExecuteSqlRawAsync(command.CommandText);
  }
  await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.__EFMigrationsHistory(MigrationId,ProductVersion) VALUES({id},{db.Model.GetProductVersion()});");
 }
 await db.Database.ExecuteSqlRawAsync(Consolidation136Sql.Read("40-reconcile.sql"));
 var after=await Fingerprints();var changed=before.Keys.Where(k=>before[k]!=after[k]).ToArray();
 if(changed.Length!=0)throw new InvalidOperationException("Original semantic record hashes changed: "+string.Join(",",changed));
 var finalTables=Convert.ToInt32(await Scalar("SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0",sqlTx));
 if(finalTables!=156)throw new InvalidOperationException("Expanded schema must have 156 tables; no source retirement allowed.");
 if(Convert.ToInt32(await Scalar("SELECT COUNT(*) FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1",sqlTx))!=0)throw new InvalidOperationException("Untrusted FK detected.");
 var report=new{status="ADDITIVE_EXPANSION_RECONCILED",target="DESKTOP-D59CRII/Wusool_Dev",physicalTables=finalTables,migrations=approved,originalTablesCompared=before.Count,originalRecordsPreserved=true,canonicalCopiesReconciled=true,applicationActivated=false,retiredTables=0,backupSha256=backup.GetProperty("sha256").GetString(),originalFingerprints=before.Select(x=>new{table=x.Key,rows=x.Value.Rows,sha256=x.Value.Hash}).ToArray()};
 // Journal before commit; a commit exception requires inspection, never blind retry or rollback claims.
 await File.WriteAllTextAsync(Path.Combine(evidence,"expansion-precommit.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
 await tx.CommitAsync();
 await File.WriteAllTextAsync(Path.Combine(evidence,"expansion-result.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
 Console.WriteLine("PASS: 156-table additive expansion; all original semantic records and copies reconciled. Activation and retirement NOT performed.");
}
catch(Exception error)
{
 try{await tx.RollbackAsync();}catch{ /* A commit may be ambiguous; inspect history and the precommit journal before retry. */ }
 await File.WriteAllTextAsync(Path.Combine(evidence,"expansion-failure.json"),JsonSerializer.Serialize(new{status="STOPPED_INSPECT_HISTORY_BEFORE_RETRY",error=error.Message,noDestructiveStageSelected=true}));
 throw;
}
