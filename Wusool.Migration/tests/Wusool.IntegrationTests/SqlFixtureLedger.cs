using System.Collections.Concurrent;
using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
namespace Wusool.IntegrationTests;
// Test-only write boundary and durable exact-PK ledger. Never records payloads, passwords or tokens.
internal sealed class SqlFixtureLedger : SaveChangesInterceptor
{
 internal sealed record Row(string Table,Dictionary<string,string> Keys);
 readonly string path;readonly object mutex=new();readonly HashSet<string> baseline=new(StringComparer.Ordinal);readonly Dictionary<string,Row> inserted=new(StringComparer.Ordinal);readonly ConcurrentDictionary<DbContext,List<EntityEntry>> pending=new();
 public Dictionary<string,string[]> Columns{get;}=new();public Dictionary<string,string[]> Keys{get;}=new();public Dictionary<string,long> BaselineCounts{get;private set;}=new();public Dictionary<string,string> BaselineHashes{get;private set;}=new();public bool CleanupSucceeded{get;private set;}
 public SqlFixtureLedger(string path){this.path=path;}
 static string Identity(Row row)=>row.Table+JsonSerializer.Serialize(row.Keys.OrderBy(k=>k.Key));
 static string Value(object? x)=>Convert.ToString(x,CultureInfo.InvariantCulture)??throw new InvalidOperationException("Null fixture key.");
 static Row Key(EntityEntry e){var key=e.Metadata.FindPrimaryKey()??throw new InvalidOperationException("Fixture entity needs primary key.");var table=e.Metadata.GetTableName()!;return new(table,key.Properties.ToDictionary(p=>p.GetColumnName(Microsoft.EntityFrameworkCore.Metadata.StoreObjectIdentifier.Table(table,e.Metadata.GetSchema()))!,p=>Value(e.Property(p.Name).CurrentValue)));}
 public async Task Initialize(SqlConnection c){
  await UserPortalFinalDatabase.Guard(c,c.Database);using(var q=c.CreateCommand()){q.CommandText="SELECT t.name,c.name FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id WHERE t.schema_id=SCHEMA_ID('dbo') AND t.name<>'__EFMigrationsHistory' ORDER BY t.name,c.column_id";using var r=await q.ExecuteReaderAsync();var pairs=new List<(string t,string c)>();while(await r.ReadAsync())pairs.Add((r.GetString(0),r.GetString(1)));foreach(var g in pairs.GroupBy(x=>x.t))Columns[g.Key]=g.Select(x=>x.c).ToArray();}
  using(var q=c.CreateCommand()){q.CommandText="SELECT t.name,c.name FROM sys.tables t JOIN sys.indexes i ON i.object_id=t.object_id AND i.is_primary_key=1 JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE t.schema_id=SCHEMA_ID('dbo') AND t.name<>'__EFMigrationsHistory' ORDER BY t.name,ic.key_ordinal";using var r=await q.ExecuteReaderAsync();var pairs=new List<(string t,string c)>();while(await r.ReadAsync())pairs.Add((r.GetString(0),r.GetString(1)));foreach(var g in pairs.GroupBy(x=>x.t))Keys[g.Key]=g.Select(x=>x.c).ToArray();}
  foreach(var (table,keys)in Keys){using var q=c.CreateCommand();q.CommandText="SELECT "+string.Join(',',keys.Select(UserPortalFinalDatabase.Q))+" FROM dbo."+UserPortalFinalDatabase.Q(table);using var r=await q.ExecuteReaderAsync();while(await r.ReadAsync())baseline.Add(Identity(new(table,keys.Select((key,i)=>(key,i)).ToDictionary(x=>x.key,x=>Value(r.GetValue(x.i))))));}
  BaselineCounts=await UserPortalFinalDatabase.Counts(c,Columns.Keys);BaselineHashes=await UserPortalFinalDatabase.Fingerprints(c,Columns,Keys);Save();
 }
 public async Task RecoverExactManifest(SqlConnection c){
  using var saved=JsonDocument.Parse(await File.ReadAllTextAsync(path));var recovery=saved.RootElement;
  if(recovery.GetProperty("cleanupSucceeded").GetBoolean())throw new InvalidOperationException("Recovery only for interrupted uncleaned ledger.");
  await UserPortalFinalDatabase.Guard(c,c.Database);
  if(!System.Text.RegularExpressions.Regex.IsMatch(c.Database,"^Wusool_UserPortal_Test_[a-f0-9]{32}$"))throw new InvalidOperationException("Owned test database required.");
  using(var q=c.CreateCommand()){q.CommandText="SELECT t.name,c.name FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id WHERE t.schema_id=SCHEMA_ID('dbo') AND t.name<>'__EFMigrationsHistory' ORDER BY t.name,c.column_id";using var r=await q.ExecuteReaderAsync();var pairs=new List<(string t,string c)>();while(await r.ReadAsync())pairs.Add((r.GetString(0),r.GetString(1)));foreach(var g in pairs.GroupBy(x=>x.t))Columns[g.Key]=g.Select(x=>x.c).ToArray();}
  using(var q=c.CreateCommand()){q.CommandText="SELECT t.name,c.name FROM sys.tables t JOIN sys.indexes i ON i.object_id=t.object_id AND i.is_primary_key=1 JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE t.schema_id=SCHEMA_ID('dbo') AND t.name<>'__EFMigrationsHistory' ORDER BY t.name,ic.key_ordinal";using var r=await q.ExecuteReaderAsync();var pairs=new List<(string t,string c)>();while(await r.ReadAsync())pairs.Add((r.GetString(0),r.GetString(1)));foreach(var g in pairs.GroupBy(x=>x.t))Keys[g.Key]=g.Select(x=>x.c).ToArray();}

  BaselineCounts=recovery.GetProperty("baselineCounts").Deserialize<Dictionary<string,long>>()!;BaselineHashes=recovery.GetProperty("baselineHashes").Deserialize<Dictionary<string,string>>()!;
  if(!Columns.Keys.Order().SequenceEqual(BaselineCounts.Keys.Order()))throw new InvalidOperationException("Recovery schema differs.");
  baseline.UnionWith(recovery.GetProperty("baselineIdentifiers").Deserialize<string[]>()!);
  foreach(var row in recovery.GetProperty("inserted").Deserialize<Row[]>()!)inserted.Add(Identity(row),row);
  await Cleanup(c);
 }
 void Before(DbContext? db){if(db==null)return;var additions=new List<EntityEntry>();lock(mutex){foreach(var e in db.ChangeTracker.Entries().Where(e=>e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)){
   if(e.Properties.Any(p=>p.Metadata.IsPrimaryKey()&&p.IsTemporary)){if(e.State!=EntityState.Added)throw new InvalidOperationException("Unexpected temporary mutation key.");additions.Add(e);continue;}
   var row=Key(e);var id=Identity(row);if(e.State==EntityState.Added){if(baseline.Contains(id))throw new InvalidOperationException("Fixture tried to replace original data.");inserted[id]=row;additions.Add(e);}else if(!inserted.ContainsKey(id))throw new InvalidOperationException("Test operation attempted to modify an original record; denied before persistence.");
  }pending[db]=additions;Save();}}
 void After(DbContext? db){if(db==null||!pending.TryRemove(db,out var additions))return;lock(mutex){foreach(var e in additions){var row=Key(e);if(baseline.Contains(Identity(row)))throw new InvalidOperationException("Generated key overlaps baseline.");inserted[Identity(row)]=row;}Save();}}
 public override InterceptionResult<int> SavingChanges(DbContextEventData e,InterceptionResult<int> r){Before(e.Context);return r;}
 public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e,InterceptionResult<int> r,CancellationToken ct=default){Before(e.Context);return ValueTask.FromResult(r);}
 public override int SavedChanges(SaveChangesCompletedEventData e,int result){After(e.Context);return result;}
 public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData e,int result,CancellationToken ct=default){After(e.Context);return ValueTask.FromResult(result);}
 void Save()=>File.WriteAllText(path,JsonSerializer.Serialize(new{testOnly=true,cleanupSucceeded=CleanupSucceeded,baselineCounts=BaselineCounts,baselineHashes=BaselineHashes,baselineIdentifiers=baseline.Order().ToArray(),inserted=inserted.Values},new JsonSerializerOptions{WriteIndented=true}));
 public async Task Cleanup(SqlConnection c){
  if(!System.Text.RegularExpressions.Regex.IsMatch(c.Database,"^Wusool_UserPortal_Test_[a-f0-9]{32}$"))throw new InvalidOperationException("Cleanup requires exact isolated database.");await UserPortalFinalDatabase.Guard(c,c.Database);var remaining=inserted.Values.ToList();
  // Break nullable FK cycles only on exact rows created by this fixture (e.g.
  // Branch -> current OperatingSchedule -> Branch). Never disable constraints.
  var nullable=new Dictionary<string,List<string>>();using(var command=c.CreateCommand()){command.CommandText="SELECT DISTINCT OBJECT_NAME(fc.parent_object_id),col.name FROM sys.foreign_key_columns fc JOIN sys.columns col ON col.object_id=fc.parent_object_id AND col.column_id=fc.parent_column_id WHERE col.is_nullable=1 AND OBJECT_SCHEMA_NAME(fc.parent_object_id)='dbo'";using var r=await command.ExecuteReaderAsync();while(await r.ReadAsync()){var table=r.GetString(0);if(!nullable.TryGetValue(table,out var list))nullable[table]=list=new();list.Add(r.GetString(1));}}
  foreach(var row in remaining){if(baseline.Contains(Identity(row)))throw new InvalidOperationException("Original row in fixture cleanup.");if(!nullable.TryGetValue(row.Table,out var columns))continue;using var command=c.CreateCommand();var conditions=new List<string>();var index=0;foreach(var (key,value)in row.Keys){var parameter="@p"+index++;conditions.Add(UserPortalFinalDatabase.Q(key)+"="+parameter);command.Parameters.AddWithValue(parameter,value);}command.CommandText="UPDATE dbo."+UserPortalFinalDatabase.Q(row.Table)+" SET "+string.Join(',',columns.Select(col=>UserPortalFinalDatabase.Q(col)+"=NULL"))+" WHERE "+string.Join(" AND ",conditions);await command.ExecuteNonQueryAsync();}
  // Delete only exact journal keys. FK enforcement chooses safe dependency order; no constraints disabled.
  while(remaining.Count>0){var progress=false;foreach(var row in remaining.ToArray()){
   if(baseline.Contains(Identity(row)))throw new InvalidOperationException("Original key in cleanup ledger.");using var q=c.CreateCommand();var index=0;var conditions=new List<string>();foreach(var (key,value)in row.Keys){var name="@p"+index++;conditions.Add(UserPortalFinalDatabase.Q(key)+"="+name);q.Parameters.AddWithValue(name,value);}q.CommandText="DELETE FROM dbo."+UserPortalFinalDatabase.Q(row.Table)+" WHERE "+string.Join(" AND ",conditions);
   try{var affected=await q.ExecuteNonQueryAsync();if(affected>1)throw new InvalidOperationException("Non-unique cleanup key.");remaining.Remove(row);progress=true;}catch(SqlException e)when(e.Number==547){/* Leave exact parent for a later dependency pass. */}
  }if(!progress)throw new InvalidOperationException("Cleanup blocked by foreign keys; exact remaining identifiers preserved in ledger.");}
  var counts=await UserPortalFinalDatabase.Counts(c,Columns.Keys);var hashes=await UserPortalFinalDatabase.Fingerprints(c,Columns,Keys);if(!counts.OrderBy(x=>x.Key).SequenceEqual(BaselineCounts.OrderBy(x=>x.Key))||!hashes.OrderBy(x=>x.Key).SequenceEqual(BaselineHashes.OrderBy(x=>x.Key)))throw new InvalidOperationException("Cleanup baseline fingerprint/count mismatch.");CleanupSucceeded=true;Save();
 }
}
