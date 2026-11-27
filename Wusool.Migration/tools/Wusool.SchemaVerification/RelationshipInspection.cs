using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Wusool.Infrastructure.Persistence;
using System.Text.Json;

internal static class RelationshipInspection
{
 public static async Task Run()
 {
  var config=new ConfigurationBuilder().AddUserSecrets("wusool-migration-foundation-web").Build();
  var connection=config.GetConnectionString("Wusool")!;
  var parsed=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection);
  if(!parsed.IntegratedSecurity||parsed.InitialCatalog!="Wusool_Dev"||!new[]{"DESKTOP-D59CRII","localhost",".","(local)"}.Contains(parsed.DataSource,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected target.");
  await using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(connection).Options,new(false,FinalModelOnly:true));
  await db.Database.OpenConnectionAsync();
  async Task<List<string[]>> Query(string sql){await using var cmd=db.Database.GetDbConnection().CreateCommand();cmd.CommandText=sql;await using var r=await cmd.ExecuteReaderAsync();var rows=new List<string[]>();while(await r.ReadAsync())rows.Add(Enumerable.Range(0,r.FieldCount).Select(i=>r.IsDBNull(i)?"":Convert.ToString(r.GetValue(i))!).ToArray());return rows;}
  var guard=await Query("SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')),DB_NAME(),(SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)");
  if(guard[0][0]!="DESKTOP-D59CRII"||guard[0][1]!="Wusool_Dev"||guard[0][2]!="136")throw new InvalidOperationException("Target guard failed.");
  var model=db.GetService<IDesignTimeModel>().Model;
  var tables=model.GetRelationalModel().Tables;
  string Signature(string t,IEnumerable<string> cols,string p,IEnumerable<string> pc)=>t+"("+string.Join(",",cols)+")->"+p+"("+string.Join(",",pc)+")";
  var ef=tables.SelectMany(t=>t.ForeignKeyConstraints.Select(f=>new{signature=Signature(t.Name,f.Columns.Select(c=>c.Name),f.PrincipalTable.Name,f.PrincipalColumns.Select(c=>c.Name)),name=f.Name,delete=f.OnDeleteAction.ToString()})).ToArray();
  var sql=await Query("SELECT t.name,STRING_AGG(CONVERT(nvarchar(max),c.name),',') WITHIN GROUP(ORDER BY fc.constraint_column_id),p.name,STRING_AGG(CONVERT(nvarchar(max),pc.name),',') WITHIN GROUP(ORDER BY fc.constraint_column_id),f.name,f.delete_referential_action_desc,CONVERT(nvarchar(1),f.is_disabled),CONVERT(nvarchar(1),f.is_not_trusted) FROM sys.foreign_keys f JOIN sys.tables t ON t.object_id=f.parent_object_id JOIN sys.tables p ON p.object_id=f.referenced_object_id JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=f.object_id JOIN sys.columns c ON c.object_id=t.object_id AND c.column_id=fc.parent_column_id JOIN sys.columns pc ON pc.object_id=p.object_id AND pc.column_id=fc.referenced_column_id GROUP BY t.name,p.name,f.name,f.delete_referential_action_desc,f.is_disabled,f.is_not_trusted");
  var live=sql.Select(r=>new{signature=r[0]+"("+r[1]+")->"+r[2]+"("+r[3]+")",name=r[4],delete=r[5],disabled=r[6],untrusted=r[7]}).ToArray();
  var candidates=model.GetEntityTypes().SelectMany(e=>e.GetProperties().Where(p=>p.Name.EndsWith("Id")&&!p.IsPrimaryKey()&&!p.GetContainingForeignKeys().Any()).Select(p=>new{entity=e.ClrType.FullName,table=e.GetTableName(),property=p.Name,type=p.ClrType.Name})).ToArray();
  var orphanCounts=new Dictionary<string,long>();
  foreach(var f in sql){var cols=f[1].Split(',');var pc=f[3].Split(',');string Q(string s)=>"["+s.Replace("]","]]")+"]";var where=string.Join(" AND ",cols.Select(c=>"c."+Q(c)+" IS NOT NULL"));var join=string.Join(" AND ",cols.Select((c,i)=>"p."+Q(pc[i])+"=c."+Q(c)));var rows=await Query("SELECT COUNT_BIG(*) FROM dbo."+Q(f[0])+" c WHERE "+where+" AND NOT EXISTS(SELECT 1 FROM dbo."+Q(f[2])+" p WHERE "+join+")");if(rows[0][0]!="0")orphanCounts[f[4]]=long.Parse(rows[0][0]);}
  // SQL Server emits NO ACTION for both EF Restrict and NoAction.
  string Delete(string value)=>value.Equals("Restrict",StringComparison.OrdinalIgnoreCase)?"NOACTION":value.Replace("_","").ToUpperInvariant();
  var deleteMismatches=ef.Where(f=>live.Any(s=>s.signature==f.signature&&Delete(s.delete)!=Delete(f.delete))).ToArray();
  var noOutgoing=await Query("SELECT t.name,CONVERT(nvarchar(20),(SELECT COUNT(*) FROM sys.foreign_keys f WHERE f.referenced_object_id=t.object_id)) FROM sys.tables t WHERE t.is_ms_shipped=0 AND NOT EXISTS(SELECT 1 FROM sys.foreign_keys f WHERE f.parent_object_id=t.object_id) ORDER BY t.name");
  var result=new{target=guard,readOnly=true,modelTables=tables.Count(),efForeignKeys=ef.Length,sqlForeignKeys=live.Length,missingInSql=ef.Where(f=>!live.Any(s=>s.signature==f.signature)),sqlOnly=live.Where(f=>!ef.Any(s=>s.signature==f.signature)),deleteMismatches,tablesWithoutOutgoingForeignKeys=noOutgoing,unmappedIdCandidates=candidates,orphans=orphanCounts,untrusted=live.Where(f=>f.disabled!="0"||f.untrusted!="0"),oneToOne=model.GetEntityTypes().Sum(e=>e.GetForeignKeys().Count(f=>f.IsUnique)),manyToOne=model.GetEntityTypes().Sum(e=>e.GetForeignKeys().Count(f=>!f.IsUnique)),pendingMigrations=(await db.Database.GetPendingMigrationsAsync()).ToArray()};
  var output=Path.GetFullPath("artifacts/database-architecture-audit/relationships-current.json");await File.WriteAllTextAsync(output,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine(await File.ReadAllTextAsync(output));
 }
}
