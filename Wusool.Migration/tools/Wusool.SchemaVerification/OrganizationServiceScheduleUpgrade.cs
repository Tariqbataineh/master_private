using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Configuration;
using Wusool.Infrastructure.Persistence;

internal static class OrganizationServiceScheduleUpgrade
{
 public static async Task Run(string[] args)
 {
  if(!args.Contains("--approved-target=DESKTOP-D59CRII/Wusool_Dev"))throw new InvalidOperationException("Exact approved development target required.");
  var folder=Path.GetFullPath("compatibility/organization-razor-mvc");var report=Path.Combine(folder,"service-schema-upgrade.json");if(File.Exists(report))throw new InvalidOperationException("Upgrade evidence already exists; inspect rather than reapply automatically.");
  using var prep=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"database-journal.json")));var p=prep.RootElement;
  if(!p.GetProperty("Ready").GetBoolean()||!p.GetProperty("BackupVerified").GetBoolean()||!p.GetProperty("RestoreVerified").GetBoolean())throw new InvalidOperationException("Verified backup and owned clone required.");
  var config=new ConfigurationBuilder().AddUserSecrets("wusool-migration-foundation-web").Build();var cs=new SqlConnectionStringBuilder(config.GetConnectionString("Wusool"));if(cs.InitialCatalog!="Wusool_Dev"||!cs.IntegratedSecurity||!new[]{".","DESKTOP-D59CRII","localhost","(local)"}.Contains(cs.DataSource,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("Connection differs.");
  var clone=p.GetProperty("TemporaryDatabase").GetString()!;if(!System.Text.RegularExpressions.Regex.IsMatch(clone,"^Wusool_UserPortal_Test_[a-f0-9]{32}$"))throw new InvalidOperationException("Exact owned clone required.");
  foreach(var file in Directory.GetFiles(folder,"fixtures-*.json")){using var j=JsonDocument.Parse(await File.ReadAllTextAsync(file));if(!j.RootElement.GetProperty("cleanupSucceeded").GetBoolean())throw new InvalidOperationException("Unresolved fixture cleanup.");}
  await using var original=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(cs.ConnectionString).Options);await original.Database.OpenConnectionAsync();var connection=(SqlConnection)original.Database.GetDbConnection();await UserRazorTestDatabase.Guard(connection,"Wusool_Dev");
  var columns=p.GetProperty("Columns").Deserialize<Dictionary<string,string[]>>()!;var keys=p.GetProperty("Keys").Deserialize<Dictionary<string,string[]>>()!;var baseline=p.GetProperty("BaselineHashes").Deserialize<Dictionary<string,string>>()!;
  if(!Equal(baseline,await UserRazorTestDatabase.Fingerprints(connection,columns,keys)))throw new InvalidOperationException("Original records differ from verified backup; stop for a fresh backup.");
  var pending=(await original.Database.GetPendingMigrationsAsync()).ToArray();var applied=(await original.Database.GetAppliedMigrationsAsync()).ToArray();if(pending.Length!=1||!pending[0].EndsWith("_ServiceScopedOperatingSchedules",StringComparison.Ordinal)||applied.Length!=18||original.Database.HasPendingModelChanges())throw new InvalidOperationException("Unexpected migration/model state.");
  var assembly=original.GetService<IMigrationsAssembly>();var migration=assembly.CreateMigration(assembly.Migrations[pending[0]],"Microsoft.EntityFrameworkCore.SqlServer");var expected=new[]{"OperatingScheduleId"};
  if(migration.UpOperations.Count!=3||migration.UpOperations.OfType<AddColumnOperation>().SingleOrDefault() is not {Table:"TicketServices",Name:"OperatingScheduleId",IsNullable:true} column||column.ClrType!=typeof(Guid)||column.DefaultValue!=null||column.DefaultValueSql!=null||migration.UpOperations.OfType<CreateIndexOperation>().SingleOrDefault() is not {Table:"TicketServices"} index||!index.Columns.SequenceEqual(new[]{"OperatingScheduleId","BranchId"})||migration.UpOperations.OfType<AddForeignKeyOperation>().SingleOrDefault() is not {Table:"TicketServices",PrincipalTable:"OperatingSchedules"} fk||!fk.Columns.SequenceEqual(new[]{"OperatingScheduleId","BranchId"})||!fk.PrincipalColumns.SequenceEqual(new[]{"Id","BranchId"})||fk.OnDelete!=Microsoft.EntityFrameworkCore.Migrations.ReferentialAction.NoAction)throw new InvalidOperationException("Only the reviewed nullable same-branch service schedule FK and index are authorized.");
  string directory;using(var q=connection.CreateCommand()){q.CommandText="SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'))";directory=Convert.ToString(await q.ExecuteScalarAsync())??throw new InvalidOperationException("Backup path absent.");}if(!Path.IsPathFullyQualified(directory))throw new InvalidOperationException("Verified SQL backup directory required.");var backup=Path.Combine(directory,"Wusool_Dev_ServiceSchedules_"+Guid.NewGuid().ToString("N")+".bak");
  using(var q=connection.CreateCommand()){q.CommandText="BACKUP DATABASE [Wusool_Dev] TO DISK=@p WITH COPY_ONLY,CHECKSUM";q.CommandTimeout=180;q.Parameters.AddWithValue("@p",backup);await q.ExecuteNonQueryAsync();}
  using(var q=connection.CreateCommand()){q.CommandText="RESTORE VERIFYONLY FROM DISK=@p WITH CHECKSUM";q.CommandTimeout=180;q.Parameters.AddWithValue("@p",backup);await q.ExecuteNonQueryAsync();}
  await File.WriteAllTextAsync(Path.Combine(folder,"service-schema-intent.json"),JsonSerializer.Serialize(new{migration=pending[0],target="DESKTOP-D59CRII/Wusool_Dev",clone,backup,backupVerified=true,operations="nullable column, same-branch foreign key, index only"}));
  var sql=original.GetService<IMigrator>().GenerateScript(applied[^1],pending[0]);await File.WriteAllTextAsync(Path.Combine(folder,"service-schedules-migration.sql"),sql);
  // First exercise exactly the same additive migration on the owned clone.
  var copy=new SqlConnectionStringBuilder(cs.ConnectionString){InitialCatalog=clone};await using(var test=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(copy.ConnectionString).Options)){await test.Database.OpenConnectionAsync();await UserRazorTestDatabase.Guard((SqlConnection)test.Database.GetDbConnection(),clone);if(!(await test.Database.GetPendingMigrationsAsync()).SequenceEqual(pending))throw new InvalidOperationException("Clone migration mismatch.");await test.GetService<IMigrator>().MigrateAsync(pending[0]);}
  await original.GetService<IMigrator>().MigrateAsync(pending[0]);
  if((await original.Database.GetPendingMigrationsAsync()).Any()||original.Database.HasPendingModelChanges()||!Equal(baseline,await UserRazorTestDatabase.Fingerprints(connection,columns,keys)))throw new InvalidOperationException("Post-upgrade verification failed.");
  using(var q=connection.CreateCommand()){q.CommandText="SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID('dbo.TicketServices') AND name='OperatingScheduleId' AND is_nullable=1 AND TYPE_NAME(user_type_id)='uniqueidentifier'";if(Convert.ToInt32(await q.ExecuteScalarAsync())!=1)throw new InvalidOperationException("Column verification failed.");}
  await File.WriteAllTextAsync(report,JsonSerializer.Serialize(new{migration=pending[0],originalTarget="DESKTOP-D59CRII/Wusool_Dev",clone,backupVerifiedAgain=true,nullableGuidColumns=expected,backup,originalRecordsUnchanged=true,pendingMigrations=0,modelMismatch=false,destructiveOperations=0},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("ORGANIZATION_SERVICE_SCHEDULE_SCHEMA_VERIFIED: one nullable FK with same-branch integrity; existing records unchanged; no business data seeded.");
 }
 static bool Equal<T>(Dictionary<string,T> a,Dictionary<string,T> b)=>a.OrderBy(x=>x.Key).SequenceEqual(b.OrderBy(x=>x.Key));
}
