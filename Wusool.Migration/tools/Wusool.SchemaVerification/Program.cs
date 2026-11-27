using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Configuration;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Schema.Catalog;
if(args.Contains("--bulk-booking-read-only")){await BulkBookingInspection.Run();return;}
if(args.Contains("--unicode-roundtrip-rollback")){await UnicodeInspection.Run();return;}
if(args.Contains("--smtp-sources-read-only")){SmtpConfigurationInspection.Run();return;}
if(args.Contains("--relationships-read-only")){await RelationshipInspection.Run();return;}
if(args.Contains("--stripe-final-result")){await StripeFinalPaymentInspection.Result();return;}
if(args.Contains("--stripe-duplicate-relay")){await StripeDuplicateRelay.Run();return;}
if(args.Contains("--stripe-final-preflight")){await StripeFinalPaymentInspection.Preflight(args.Contains("--existing-session-client-validation-correction"));return;}
if(args.Contains("--stripe-first-inspect")){await StripeFirstCheckoutVerification.Run();return;}
if(args.Contains("--stripe-local-visual-refresh")){await StripeLocalVisualRefresh.Run(args);return;}
if(args.Contains("--stripe-local-webhook")){await StripeLocalWebhook.Run(args);return;}
if(args.Contains("--stripe-local-prepare")){await StripeLocalSetup.Run(args);return;}
if(args.Contains("--organization-authoring-upgrade")){await OrganizationAuthoringUpgrade.Run(args);return;}

if(args.Contains("--organization-service-schedules-upgrade")){await OrganizationServiceScheduleUpgrade.Run(args);return;}
if(args.Contains("--organization-preferences-upgrade")){await OrganizationPreferenceUpgrade.Run(args);return;}
if(args.Contains("--user-razor-prepare")){await UserRazorTestDatabase.Run(args);return;}
if(args.Contains("--user-preference-key-upgrade")){await UserAccessNeedKeyUpgrade.Run(args);return;}
if(args.Contains("--user-final-cleanup")||args.Contains("--user-razor-cleanup")){await UserPortalFinalCleanup.Run(args);return;}
if(args.Contains("--user-final-upgrade")){await UserPortalFinalDatabase.Run(args);return;}
if(args.Contains("--admin-upgrade")){await AdminUpgrade.Run(args);return;}

// Explicit maintenance tool, not an application API or runtime business fallback.
var output = Path.GetFullPath(args.LastOrDefault() ?? "compatibility/complete-schema/verification.json");
var offline = args.Contains("--offline", StringComparer.Ordinal);
var options = new DbContextOptionsBuilder<WusoolDbContext>();
if (offline) options.UseSqlServer();
else
{
    if (!args.Contains("--approved-target=DESKTOP-D59CRII/Wusool_Dev", StringComparer.Ordinal)) throw new InvalidOperationException("Exact development target approval is required.");
    var config = new ConfigurationBuilder().AddUserSecrets("wusool-migration-foundation-web").Build();
    var connection = config.GetConnectionString("Wusool") ?? throw new InvalidOperationException("Development secret is not configured.");
    var parsed = new SqlConnectionStringBuilder(connection);
    if (parsed.InitialCatalog != "Wusool_Dev" || !parsed.IntegratedSecurity || !new[] { ".", "DESKTOP-D59CRII", "localhost", "(local)" }.Contains(parsed.DataSource, StringComparer.OrdinalIgnoreCase)) throw new InvalidOperationException("Secret targets an unapproved server/database/authentication method.");
    options.UseSqlServer(connection);
}
await using var db = new WusoolDbContext(options.Options);
var model = db.GetService<IDesignTimeModel>().Model;
var relational = model.GetRelationalModel();
var tables = relational.Tables.OrderBy(t => t.Name).ToArray();
var migrations = db.GetService<IMigrationsAssembly>();
var reviews = migrations.Migrations.Select(m =>
{
    var migration = migrations.CreateMigration(m.Value, "Microsoft.EntityFrameworkCore.SqlServer");
    var prohibited = migration.UpOperations.Where(o => o is DropTableOperation or DropColumnOperation or DeleteDataOperation or UpdateDataOperation or InsertDataOperation or SqlOperation or RenameTableOperation or RenameColumnOperation).Select(o => o.GetType().Name).ToList();
    foreach(var alter in migration.UpOperations.OfType<AlterColumnOperation>())
    {
        var old = alter.OldColumn;
        var widening = old.ClrType == alter.ClrType && (!old.IsNullable || alter.IsNullable) &&
            (old.MaxLength == alter.MaxLength || old.MaxLength.HasValue && alter.MaxLength.HasValue && alter.MaxLength >= old.MaxLength);
        if (!widening) prohibited.Add("Unsafe/unreviewed AlterColumn: " + alter.Table + "." + alter.Name);
    }
    return new { id = m.Key, createdTables = migration.UpOperations.OfType<CreateTableOperation>().Select(t => t.Name).ToArray(), prohibitedOperations = prohibited };
}).ToArray();
if (reviews.Any(r => r.prohibitedOperations.Count != 0)) throw new InvalidOperationException("Migration safety review requires intervention.");
var evidence = tables.Select(t => new
{
    table = t.Name, schema = t.Schema ?? "dbo",
    entityTypes = model.GetEntityTypes().Where(e=>e.GetTableName()==t.Name).Select(e=>e.ClrType.FullName).ToArray(),
    columns = t.Columns.Select(c => new { c.Name, c.StoreType, c.IsNullable }).ToArray(),
    primaryKey = t.PrimaryKey?.Name,
    uniqueConstraints = t.UniqueConstraints.Select(c => new { c.Name, columns=c.Columns.Select(x=>x.Name).ToArray() }).ToArray(),
    indexes = t.Indexes.Select(i => new { i.Name, i.IsUnique, columns = i.Columns.Select(c => c.Name).ToArray(), filter = i.Filter }).ToArray(),
    foreignKeys = t.ForeignKeyConstraints.Select(f => new { f.Name, target = f.PrincipalTable.Name, columns = f.Columns.Select(c => c.Name).ToArray(), principalColumns = f.PrincipalColumns.Select(c => c.Name).ToArray(), deleteAction=f.OnDeleteAction.ToString() }).ToArray(),
    checks = t.CheckConstraints.Select(c => new { c.Name, c.Sql }).ToArray()
}).ToArray();
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
if (offline)
{
    await File.WriteAllTextAsync(output, JsonSerializer.Serialize(new { offline = true, modelTables = tables.Length, migrations = reviews, tables = evidence }, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"OFFLINE_SCHEMA_REVIEW_PASS tables={tables.Length} migrations={reviews.Length}");
    return;
}
await db.Database.OpenConnectionAsync();
await using(var guard = db.Database.GetDbConnection().CreateCommand())
{
    guard.CommandText = "SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')), CONVERT(nvarchar(128),SERVERPROPERTY('InstanceName')), DB_NAME(), CONVERT(nvarchar(40),CONNECTIONPROPERTY('auth_scheme'));";
    await using var reader = await guard.ExecuteReaderAsync();
    if(!await reader.ReadAsync() || reader.GetString(0) != "DESKTOP-D59CRII" || !reader.IsDBNull(1) || reader.GetString(2) != "Wusool_Dev" || !new[]{"NTLM","KERBEROS"}.Contains(reader.GetString(3),StringComparer.OrdinalIgnoreCase)) throw new InvalidOperationException("Actual SQL target does not match approval.");
}
var failures = new List<string>();
if(args.Contains("--portal-read-only",StringComparer.Ordinal))
{
    var portal=new Wusool.Infrastructure.Catalog.UserPortal(db);
    var catalog=await portal.CatalogAsync(default);
    var portalApplied=await db.Database.GetAppliedMigrationsAsync();var portalPending=await db.Database.GetPendingMigrationsAsync();var identityUsers=await db.Users.AsNoTracking().CountAsync();var identityRoles=await db.Roles.AsNoTracking().CountAsync();
    var readProbes=new List<string>();
    // SQL translation/read checks only. Empty owner is not an authenticated account or a provisioned identity.
    if(identityUsers==0){await portal.ReviewsAsync("",true,default);await portal.ReviewsAsync("",false,default);await portal.ReportsAsync("",default);await portal.JobsAsync(default);await portal.ApplicationsAsync("",default);await portal.FavoritesAsync("",default);foreach(var kind in new[]{"interviews","offers","exams"})await portal.RecruitmentRecordsAsync("",kind,default);readProbes.AddRange(new[]{"my reviews","public reviews","reports","jobs","applications","favorites","interviews","offers","exams"});}
    var result=new{target="DESKTOP-D59CRII/Wusool_Dev",readOnly=true,readProbes,probeContext="No authenticated identity: unmatched empty owner, SQL translation/read checks only",identityUsers,identityRoles,appliedMigrations=portalApplied.ToArray(),pendingMigrations=portalPending.ToArray(),organizations=catalog.Organizations.Count,branches=catalog.Branches.Count,services=catalog.Services.Count,organizationServices=catalog.OrganizationServices.Count,facilities=catalog.Branches.Sum(b=>b.Facilities.Count),bookableServices=catalog.Services.Count(s=>s.BookingEligible),noSourceSnapshotsExposed=true,sqlWrites=0,authenticatedUserMutationTests="Blocked: no approved SQL Identity test accounts."};
    await File.WriteAllTextAsync(output,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine(JsonSerializer.Serialize(result));return;
}
var counts = new Dictionary<string,long>();
async Task<List<string[]>> Query(string sql)
{
    await using var command=db.Database.GetDbConnection().CreateCommand();command.CommandText=sql;
    await using var reader=await command.ExecuteReaderAsync();var list=new List<string[]>();
    while(await reader.ReadAsync()) list.Add(Enumerable.Range(0,reader.FieldCount).Select(i=>reader.IsDBNull(i)?"":Convert.ToString(reader.GetValue(i),System.Globalization.CultureInfo.InvariantCulture)!).ToArray());
    return list;
}
var actualColumns=await Query("SELECT t.name,c.name,ty.name,c.max_length,c.precision,c.scale,c.is_nullable FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id JOIN sys.types ty ON ty.user_type_id=c.user_type_id WHERE SCHEMA_NAME(t.schema_id)='dbo'");
var actualKeys=(await Query("SELECT t.name,k.name FROM sys.key_constraints k JOIN sys.tables t ON t.object_id=k.parent_object_id")).Select(x=>(x[0],x[1])).ToHashSet();
var actualIndexes=await Query("SELECT t.name,i.name,i.is_unique,ISNULL(i.filter_definition,''),i.is_disabled,i.type FROM sys.indexes i JOIN sys.tables t ON t.object_id=i.object_id WHERE i.name IS NOT NULL");
var actualForeign=await Query("SELECT t.name,f.name,rt.name,f.is_disabled,f.is_not_trusted,f.delete_referential_action_desc FROM sys.foreign_keys f JOIN sys.tables t ON t.object_id=f.parent_object_id JOIN sys.tables rt ON rt.object_id=f.referenced_object_id");
var actualChecks=await Query("SELECT t.name,c.name,c.is_disabled,c.is_not_trusted FROM sys.check_constraints c JOIN sys.tables t ON t.object_id=c.parent_object_id");
var foreignColumns=await Query("SELECT f.name,pc.name,rc.name,fc.constraint_column_id FROM sys.foreign_keys f JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=f.object_id JOIN sys.columns pc ON pc.object_id=fc.parent_object_id AND pc.column_id=fc.parent_column_id JOIN sys.columns rc ON rc.object_id=fc.referenced_object_id AND rc.column_id=fc.referenced_column_id ORDER BY f.name,fc.constraint_column_id");
var indexColumns=await Query("SELECT t.name,i.name,c.name,ic.key_ordinal FROM sys.indexes i JOIN sys.tables t ON t.object_id=i.object_id JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE ic.key_ordinal > 0 ORDER BY t.name,i.name,ic.key_ordinal");
string StoreType(string[] c)
{
    var type=c[2];int length=int.Parse(c[3]);
    return type switch {
        "nvarchar" or "nchar" => type+"("+(length==-1?"max":(length/2).ToString())+")",
        "varchar" or "char" or "varbinary" or "binary" => type+"("+(length==-1?"max":length.ToString())+")",
        "decimal" or "numeric" => "decimal("+c[4]+","+c[5]+")",
        "datetimeoffset" or "datetime2" or "time" => type+(c[5]=="7"?"":"("+c[5]+")"),
        _ => type
    };
}
string Normal(string text)=>new string(text.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
foreach(var table in evidence)
{
    foreach(var col in table.columns)
    {
        var actual=actualColumns.SingleOrDefault(c=>c[0]==table.table && c[1]==col.Name);
        if(actual is null || StoreType(actual)!=col.StoreType || (actual[6]=="True" || actual[6]=="1")!=col.IsNullable) failures.Add("Column mismatch: "+table.table+"."+col.Name);
    }
    if(table.primaryKey is null || !actualKeys.Contains((table.table,table.primaryKey))) failures.Add("Missing primary key: "+table.table);
    if(!actualIndexes.Any(i=>i[0]==table.table && i[1]==table.primaryKey && i[5]==(table.table=="UserSavedPlaces"?"2":"1"))) failures.Add("Primary key index layout mismatch: "+table.table);
    foreach(var key in table.uniqueConstraints)
    {
        if(!actualKeys.Contains((table.table,key.Name))) failures.Add("Missing key: "+key.Name);
        if(!indexColumns.Where(c=>c[0]==table.table && c[1]==key.Name).Select(c=>c[2]).SequenceEqual(key.columns)) failures.Add("Key columns mismatch: "+key.Name);
    }
    foreach(var idx in table.indexes)
    {
        var actual=actualIndexes.SingleOrDefault(i=>i[0]==table.table && i[1]==idx.Name);
        if(actual is null || (actual[2]=="True"||actual[2]=="1")!=idx.IsUnique || actual[4] is "True" or "1") failures.Add("Index mismatch: "+idx.Name);
        if(!indexColumns.Where(c=>c[0]==table.table && c[1]==idx.Name).Select(c=>c[2]).SequenceEqual(idx.columns)) failures.Add("Index columns mismatch: "+idx.Name);
        if(actual is not null && Normal(actual[3])!=Normal(idx.filter??"")) failures.Add("Index filter mismatch: "+idx.Name);
        if(table.table=="UserSavedPlaces" && idx.Name=="IX_UserSavedPlaces_BranchId" && actual?[5]!="1") failures.Add("Saved places clustered index was not corrected.");
    }
    foreach(var fk in table.foreignKeys)
    {
        if(!actualForeign.Any(f=>f[0]==table.table && f[1]==fk.Name && f[2]==fk.target && f[3] is "False" or "0" && f[4] is "False" or "0")) failures.Add("FK mismatch/untrusted: "+fk.Name);
        if(!actualForeign.Any(f=>f[0]==table.table && f[1]==fk.Name && Normal(f[5])==Normal(fk.deleteAction=="Restrict"?"NoAction":fk.deleteAction))) failures.Add("FK delete behavior mismatch: "+fk.Name);
        var actual=foreignColumns.Where(f=>f[0]==fk.Name).ToArray();
        if(!actual.Select(f=>f[1]).SequenceEqual(fk.columns)||!actual.Select(f=>f[2]).SequenceEqual(fk.principalColumns)) failures.Add("FK columns mismatch: "+fk.Name);
    }
    foreach(var check in table.checks) if(!actualChecks.Any(c=>c[0]==table.table&&c[1]==check.Name&&c[2] is "False" or "0"&&c[3] is "False" or "0")) failures.Add("Check mismatch/untrusted: "+check.Name);
    // Schema verification intentionally visits each mapped table once; no runtime business graph is loaded.
    var sql="SELECT COUNT_BIG(*) AS [Value] FROM [dbo].["+table.table.Replace("]","]]")+ "]";
    counts[table.table]=await db.Database.SqlQueryRaw<long>(sql).SingleAsync();
}
var pending=(await db.Database.GetPendingMigrationsAsync()).ToArray();
var applied=(await db.Database.GetAppliedMigrationsAsync()).ToArray();
if(pending.Length>0||db.Database.HasPendingModelChanges()) failures.Add("Pending migration/model changes remain.");
var roundTrip=false;var optimisticConcurrency=false;
if(failures.Count==0)
{
    // A technical schema-verification row only, always rolled back. No user/role/catalog fixture.
    await using(var transaction=await db.Database.BeginTransactionAsync())
    {
        try
        {
            var row=new Wusool.Domain.Schema.Administration.PlatformSetting{Key="schema-check-"+Guid.NewGuid().ToString("N"),Value="schema-verification",ValueType="string"};
            db.Set<Wusool.Domain.Schema.Administration.PlatformSetting>().Add(row);await db.SaveChangesAsync();var id=row.Id;var oldVersion=row.Version;
            db.ChangeTracker.Clear();var loaded=await db.Set<Wusool.Domain.Schema.Administration.PlatformSetting>().SingleAsync(x=>x.Id==id);
            roundTrip=loaded.Key==row.Key && loaded.CreatedAt!=default && loaded.Version==oldVersion;
            loaded.Value="schema-verified";await db.SaveChangesAsync();
            db.Entry(loaded).Property(x=>x.Version).OriginalValue=oldVersion;loaded.Value="stale-write-must-fail";
            try{await db.SaveChangesAsync();}catch(DbUpdateConcurrencyException){optimisticConcurrency=true;}
        }
        finally {await transaction.RollbackAsync();db.ChangeTracker.Clear();}
    }
    if(await db.Set<Wusool.Domain.Schema.Administration.PlatformSetting>().LongCountAsync()!=counts["PlatformSettings"]) failures.Add("Technical verification rollback did not restore initial count.");
    if(!roundTrip||!optimisticConcurrency) failures.Add("EF round-trip/concurrency verification failed.");
}
var actualTableCount=(await Query("SELECT COUNT(*) FROM sys.tables WHERE SCHEMA_NAME(schema_id)='dbo'"))[0][0];
await File.WriteAllTextAsync(output,JsonSerializer.Serialize(new { target="DESKTOP-D59CRII/Wusool_Dev", connectionVerified=true, modelTables=tables.Length, totalDatabaseTables=int.Parse(actualTableCount), appliedMigrations=applied,pendingMigrations=pending,modelMismatch=db.Database.HasPendingModelChanges(),rowCounts=counts,efRoundTripRolledBack=roundTrip,optimisticConcurrencyVerified=optimisticConcurrency,failures,tables=evidence },new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"SCHEMA_VERIFICATION tables={actualTableCount} mapped={tables.Length} migrations={applied.Length} failures={failures.Count} roundTrip={roundTrip} concurrency={optimisticConcurrency}");
foreach(var failure in failures) Console.WriteLine(failure);
if(failures.Count>0) Environment.ExitCode=1;

