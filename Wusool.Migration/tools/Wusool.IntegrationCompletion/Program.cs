using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Wusool.Domain.Catalog;
using Wusool.Domain.Bookings;
using Wusool.Infrastructure.Catalog;
using Wusool.Infrastructure.Profiles;
using Wusool.Infrastructure.Persistence;

var config=new ConfigurationBuilder().AddUserSecrets("wusool-migration-foundation-web").Build();
var cs=config.GetConnectionString("Wusool")??throw new InvalidOperationException("SQL configuration required.");
var target=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(cs);
if(target.InitialCatalog!="Wusool_Dev"||!target.IntegratedSecurity||!new[]{".","localhost","desktop-d59crii","(local)"}.Contains(target.DataSource.ToLowerInvariant()))throw new InvalidOperationException("Unexpected SQL target.");
await using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(cs).Options,new Consolidation136Settings(true));
await db.Database.OpenConnectionAsync(); // existing readiness interceptor remains mandatory
var folder=Path.GetFullPath("artifacts/integration-completion");Directory.CreateDirectory(folder);
using var reviewed=args.Contains("--apply")?JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"affected-records-before.json"))):null;
if(args.Contains("--schema-addendum"))
{
 using var backup=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"database-backup.json")));
 if(!backup.RootElement.GetProperty("verified").GetBoolean())throw new InvalidOperationException("Verified backup required.");
 var pending=(await db.Database.GetPendingMigrationsAsync()).ToArray();
 if(pending.Length!=1||!pending[0].EndsWith("_OrganizationServiceImageScope",StringComparison.Ordinal))throw new InvalidOperationException("Only the reviewed organization-service image addendum may be pending.");
 var assembly=db.GetService<IMigrationsAssembly>();var migration=assembly.CreateMigration(assembly.Migrations[pending[0]],"Microsoft.EntityFrameworkCore.SqlServer");
 if(migration.UpOperations.Any(o=>o is not(AddColumnOperation or CreateIndexOperation or AddForeignKeyOperation or AddCheckConstraintOperation)))throw new InvalidOperationException("Unrelated migration operation rejected.");
 await using var schema=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(cs).AddInterceptors(new Consolidation136ReadinessInterceptor()).Options,new Consolidation136Settings(false,false,true));
 await schema.Database.MigrateAsync();
 await File.WriteAllTextAsync(Path.Combine(folder,"image-addendum-review.json"),JsonSerializer.Serialize(new{migration=pending[0],operations=migration.UpOperations.Select(o=>o.GetType().Name),destructiveOperations=0,applied=true,readinessPreserved=true},new JsonSerializerOptions{WriteIndented=true}));
 Console.WriteLine("Reviewed additive organization-service image scope applied through EF Core.");return;
}
if(args.Contains("--verify"))
{
 var checks=new List<string>();
 var distinctSql="SELECT COALESCE(MAX(n),0) AS [Value] FROM (SELECT BranchId,COUNT(*) n FROM (SELECT BranchId,dbo.WusoolServiceKey(Name) COLLATE Latin1_General_100_BIN2 ServiceKey FROM dbo.TicketServices WHERE Active=1 AND IsRemoved=0 UNION SELECT BranchId,dbo.WusoolServiceKey(Name) COLLATE Latin1_General_100_BIN2 FROM dbo.BranchDeclaredServices WHERE IsArchived=0) k GROUP BY BranchId) counts";
 var maxServices=await db.Database.SqlQueryRaw<int>(distinctSql).SingleAsync();
 if(maxServices>4)throw new InvalidOperationException("Combined service limit violated.");checks.Add("Every branch has at most four combined canonical service names.");
 if(await db.Set<Branch>().Where(b=>b.Active&&!b.IsDeleted).GroupBy(b=>b.OrganizationId).AnyAsync(g=>g.Count()>2))throw new InvalidOperationException("Branch limit violated.");checks.Add("Every organization has at most two active branches.");
 foreach(var name in new[]{" Service  A ","SERVICE\tA"," خدمة  مراجعة ","خدمة\u00a0مراجعة"})
  if(await db.Database.SqlQuery<string>($"SELECT dbo.WusoolServiceKey({name}) AS [Value]").SingleAsync()!=CatalogLimits.Key(name))throw new InvalidOperationException("SQL/application canonical keys differ.");
 checks.Add("SQL and application duplicate-name normalization agree for case and whitespace, including Arabic/NBSP.");
 async Task Reject(Func<Task> action,int expected)
 {
  await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
  var rejected=false;
  try{await action();}
  catch(Exception e){var sql=e as Microsoft.Data.SqlClient.SqlException??e.InnerException as Microsoft.Data.SqlClient.SqlException;if(sql?.Number!=expected)throw;rejected=true;}
  finally{await tx.RollbackAsync();db.ChangeTracker.Clear();}
  if(!rejected)throw new InvalidOperationException("Expected SQL capacity/retention rejection did not occur.");
 }
 var fullOrganizations=await db.Set<Branch>().Where(b=>b.Active&&!b.IsDeleted).GroupBy(b=>b.OrganizationId).Where(g=>g.Count()==2).Select(g=>g.Key).ToArrayAsync();
 var inactiveBranch=await db.Set<Branch>().AsNoTracking().Where(b=>!b.Active&&!b.IsDeleted&&fullOrganizations.Contains(b.OrganizationId)).OrderBy(b=>b.Id).Select(b=>b.Id).FirstAsync();
 await Reject(async()=>{var row=await db.Set<Branch>().SingleAsync(b=>b.Id==inactiveBranch);row.Active=true;await db.SaveChangesAsync();},51002);
 checks.Add("A third branch activation fails in SQL and rolls back.");
 var labelKeys=await db.Set<BranchDeclaredService>().AsNoTracking().Select(s=>new{s.BranchId,s.Name}).ToArrayAsync();
 var ticketKeys=await db.Set<TicketService>().AsNoTracking().Where(s=>s.Active&&!s.IsRemoved).Select(s=>new{s.BranchId,s.Name}).ToArrayAsync();
 var keys=labelKeys.Concat(ticketKeys).GroupBy(s=>s.BranchId).ToDictionary(g=>g.Key,g=>g.Select(s=>CatalogLimits.Key(s.Name)).ToHashSet());
 var inactiveTickets=await db.Set<TicketService>().AsNoTracking().Where(s=>!s.Active&&!s.IsRemoved).Select(s=>new{s.Id,s.BranchId,s.Name}).ToArrayAsync();
 var ticket=inactiveTickets.First(s=>keys.TryGetValue(s.BranchId,out var names)&&names.Count==4&&!names.Contains(CatalogLimits.Key(s.Name)));
 await Reject(async()=>{var row=await db.Set<TicketService>().SingleAsync(s=>s.Id==ticket.Id);row.Active=true;await db.SaveChangesAsync();},51004);
 checks.Add("A fifth combined service introduced through TicketServices fails in SQL and rolls back.");
 var retiredLabels=await db.Set<BranchDeclaredService>().IgnoreQueryFilters().AsNoTracking().Where(s=>s.IsArchived).Select(s=>new{s.BranchId,s.Position,s.Name}).ToArrayAsync();
 var label=retiredLabels.First(s=>keys.TryGetValue(s.BranchId,out var names)&&names.Count==4&&!names.Contains(CatalogLimits.Key(s.Name)));
 await Reject(async()=>{var row=await db.Set<BranchDeclaredService>().IgnoreQueryFilters().SingleAsync(s=>s.BranchId==label.BranchId&&s.Position==label.Position);row.IsArchived=false;await db.SaveChangesAsync();},51004);
 checks.Add("A fifth combined service introduced through declared labels fails in SQL and rolls back.");
 await using(var tx=await db.Database.BeginTransactionAsync())
 {
  var row=await db.Set<BranchDeclaredService>().IgnoreQueryFilters().SingleAsync(s=>s.BranchId==label.BranchId&&s.Position==label.Position);
  row.Name=" "+keys[row.BranchId].Order().First().ToUpperInvariant().Replace(" ","  ")+" ";row.IsArchived=false;await db.SaveChangesAsync();
  if(await db.Database.SqlQueryRaw<int>(distinctSql).SingleAsync()>4)throw new InvalidOperationException("Duplicate counted twice.");
  await tx.RollbackAsync();db.ChangeTracker.Clear();
 }
 checks.Add("A case/space duplicate can share an existing service identity without consuming a fifth slot; test transaction rolled back.");
 await Reject(async()=>{await db.Set<BranchDeclaredService>().IgnoreQueryFilters().Where(s=>s.BranchId==label.BranchId&&s.Position==label.Position).ExecuteDeleteAsync();},51006);
 checks.Add("SQL blocks permanent deletion of an archived declared row.");
 var imagePath=Path.GetFullPath("src/Wusool.Web/wwwroot/public/images/logo-union-bank.png");var image=await File.ReadAllBytesAsync(imagePath);UserMedia.Validate("logo.png","image/png",image);
 var store=new PrivateProfileFileStore(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(cs).Options,new Consolidation136Settings(true));
 var storageKey=await store.WriteAsync(image,default);
 if(!SHA256.HashData(await store.ReadAsync(storageKey,default)).SequenceEqual(SHA256.HashData(image)))throw new InvalidOperationException("SQL image bytes changed.");
 await store.ConfirmAsync(storageKey,default);await store.DeleteAsync(storageKey,default);
 if(!await db.PrivateStoredFiles.AnyAsync(f=>f.StorageKey==storageKey&&f.IsRetired&&f.Size==image.Length))throw new InvalidOperationException("Retired bytes were not preserved.");
 try{await store.ReadAsync(storageKey,default);throw new InvalidOperationException("Retired file remained downloadable.");}catch(FileNotFoundException){}
 await Reject(async()=>{await db.PrivateStoredFiles.Where(f=>f.StorageKey==storageKey).ExecuteDeleteAsync();},51006);
 checks.Add("Actual image bytes upload/read/confirm/retire through the shared SQL store; SHA-256 matches, retired bytes remain stored and are denied on read.");
 foreach(var invalid in new[]{("bad.svg","image/svg+xml",image),("../logo.png","image/png",image),("bad.jpg","image/jpeg",new byte[]{1,2,3})})
 {try{UserMedia.Validate(invalid.Item1,invalid.Item2,invalid.Item3);throw new InvalidOperationException("Invalid image accepted.");}catch(Wusool.Application.Catalog.ResourceFailure){}}
 checks.Add("SVG, traversal filenames and MIME/container mismatch rejected.");
 var missingCurrentCv=await db.UserCvDocuments.AsNoTracking().CountAsync(c=>c.IsCurrent&&!db.PrivateStoredFiles.Any(f=>f.StorageKey==c.StorageKey&&!f.IsRetired));
 if(missingCurrentCv!=0)throw new InvalidOperationException("A current CV lacks SQL bytes.");
 checks.Add("Current CV references all retain available SQL binary content.");
 var remaining=await db.MediaAssets.AsNoTracking().CountAsync(m=>m.StorageKey!=null&&!db.PrivateStoredFiles.Any(f=>f.StorageKey==m.StorageKey&&!f.IsRetired));
 await File.WriteAllTextAsync(Path.Combine(folder,"sql-verification.json"),JsonSerializer.Serialize(new{passed=true,checks,maxServices,missingSqlMedia=remaining,missingCurrentCv,testBinaryRetainedAsArchived=storageKey,liveMutationTests="capacity attempts rolled back; one explicit archived binary probe retained",utc=DateTimeOffset.UtcNow},new JsonSerializerOptions{WriteIndented=true}));
 Console.WriteLine(JsonSerializer.Serialize(new{passed=true,checks=checks.Count,maxServices,missingSqlMedia=remaining,missingCurrentCv}));return;
}
if(args.Contains("--locate-media")||args.Contains("--import-media"))
{
 var root=config["ProfileDocuments:RootPath"];
 var missing=await db.MediaAssets.AsNoTracking().Where(m=>m.StorageKey!=null&&!db.PrivateStoredFiles.Any(f=>f.StorageKey==m.StorageKey)).Select(m=>new{m.Id,m.StorageKey,m.OriginalName,m.ContentHash,m.Length,m.ContentType}).ToArrayAsync();
 var candidates=root!=null&&Path.IsPathFullyQualified(root)&&Directory.Exists(root)?Directory.EnumerateFiles(root,"*",new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=4,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=true}).Take(10000).ToArray():[];
 var results=new List<object>();
 var originalArchive=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Wusool_Original_Vision_Media.zip");
 using var original=File.Exists(originalArchive)?System.IO.Compression.ZipFile.OpenRead(originalArchive):null;
 foreach(var m in missing)
 {
  var match=candidates.FirstOrDefault(p=>Path.GetFileName(p).Contains(m.StorageKey!,StringComparison.Ordinal)&&new FileInfo(p).Length==m.Length&&m.ContentHash!=null&&SHA256.HashData(File.ReadAllBytes(p)).SequenceEqual(m.ContentHash));
  byte[]? recovered=match==null?null:await File.ReadAllBytesAsync(match);
  if(recovered==null&&original!=null&&m.ContentHash!=null)
  {
   foreach(var entry in original.Entries.Where(e=>e.Length==m.Length&&e.Length<=8*1024*1024&&new[]{".jpg",".jpeg",".png",".webp"}.Contains(Path.GetExtension(e.Name).ToLowerInvariant())))
   {
    using var stream=entry.Open();using var buffer=new MemoryStream();await stream.CopyToAsync(buffer);
    var bytes=buffer.ToArray();if(SHA256.HashData(bytes).SequenceEqual(m.ContentHash)){recovered=bytes;match=originalArchive+"!"+entry.FullName;break;}
   }
  }
  if(recovered!=null&&args.Contains("--import-media"))
  {
   if(!File.Exists(Path.Combine(folder,"database-backup.json")))throw new InvalidOperationException("Verified backup required.");
   var bytes=recovered;Wusool.Infrastructure.Catalog.UserMedia.Validate(m.OriginalName!,m.ContentType!,bytes);
   db.PrivateStoredFiles.Add(new(){StorageKey=m.StorageKey!,Content=bytes,Sha256=SHA256.HashData(bytes),Size=bytes.LongLength,CreatedAt=DateTimeOffset.UtcNow,IsConfirmed=true});await db.SaveChangesAsync();
  }
  results.Add(new{m.Id,matched=match!=null,source=match,imported=match!=null&&args.Contains("--import-media")});
 }
 await File.WriteAllTextAsync(Path.Combine(folder,args.Contains("--import-media")?"media-import.json":"media-recovery-preflight.json"),JsonSerializer.Serialize(new{configuredRoot=root,results},new JsonSerializerOptions{WriteIndented=true}));
 Console.WriteLine(JsonSerializer.Serialize(new{missing=missing.Length,matched=results.Count(x=>JsonSerializer.SerializeToElement(x).GetProperty("matched").GetBoolean()),configuredRoot=root}));return;
}
if(args.Contains("--backup"))
{
 var backupRoot=await db.Database.SqlQueryRaw<string>("SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath')) AS [Value]").SingleAsync();
 if(!Path.IsPathFullyQualified(backupRoot))throw new InvalidOperationException("SQL backup directory is not absolute.");
 var path=Path.Combine(backupRoot,"Wusool_Dev_integration_"+DateTimeOffset.UtcNow.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N")+".bak");
 db.Database.SetCommandTimeout(600);
 await db.Database.ExecuteSqlInterpolatedAsync($"BACKUP DATABASE [Wusool_Dev] TO DISK={path} WITH COPY_ONLY,CHECKSUM,INIT;");
 await db.Database.ExecuteSqlInterpolatedAsync($"RESTORE VERIFYONLY FROM DISK={path} WITH CHECKSUM;");
 await File.WriteAllTextAsync(Path.Combine(folder,"database-backup.json"),JsonSerializer.Serialize(new{path,verified=true,utc=DateTimeOffset.UtcNow,provider=db.Database.ProviderName},new JsonSerializerOptions{WriteIndented=true}));
 Console.WriteLine("SQL COPY_ONLY backup and checksum verification passed.");return;
}
var branches=await db.Set<Branch>().AsNoTracking().OrderBy(b=>b.Id).Select(b=>new BranchRow(b.Id,b.OrganizationId,b.Name,b.Active,b.IsDeleted,b.IsPublished,b.DetailsComplete,b.CreatedAt,b.Version,db.Set<Booking>().Count(x=>x.BranchId==b.Id&&!x.IsDeleted),db.Set<Booking>().Count(x=>x.BranchId==b.Id&&!x.IsDeleted&&(x.Status=="pending"||x.Status=="confirmed"||x.Status=="in-progress")),db.VisitReviews.Count(x=>x.BranchId==b.Id))).ToArrayAsync();
var tickets=await db.Set<TicketService>().AsNoTracking().OrderBy(s=>s.Id).Select(s=>new TicketRow(s.Id,s.BranchId,s.OrganizationId,s.Name,s.Active,s.IsRemoved,s.IsPublished,s.Status,s.Version,db.Set<Booking>().Count(x=>x.ServiceId==s.Id&&!x.IsDeleted),db.Set<Booking>().Count(x=>x.ServiceId==s.Id&&!x.IsDeleted&&(x.Status=="pending"||x.Status=="confirmed"||x.Status=="in-progress")))).ToArrayAsync();
var labels=await db.Set<BranchDeclaredService>().IgnoreQueryFilters().AsNoTracking().OrderBy(s=>s.BranchId).ThenBy(s=>s.Position).Select(s=>new LabelRow(s.BranchId,s.Position,s.Name)).ToArrayAsync();
var retainBranches=branches.Where(b=>b.Active&&!b.Deleted&&Key(b.Name).Length>=2).GroupBy(b=>b.Organization).SelectMany(g=>g.OrderByDescending(b=>b.LiveBookings).ThenByDescending(b=>b.Bookings+b.Reviews).ThenByDescending(b=>b.Published&&b.Complete).ThenBy(b=>b.Created??DateTimeOffset.MaxValue).ThenBy(b=>b.Id).Take(2)).Select(b=>b.Id).ToHashSet();
var archiveBranches=branches.Where(b=>b.Active&&!b.Deleted&&!retainBranches.Contains(b.Id)).ToArray();
var servicePlans=branches.Select(b=>{
 var activeTickets=tickets.Where(s=>s.Branch==b.Id&&s.Active&&!s.Removed).ToArray();var declared=labels.Where(s=>s.Branch==b.Id).ToArray();
 var keys=activeTickets.Select(s=>new{Key=Key(s.Name),s.LiveBookings,s.Bookings,Ticket=true}).Concat(declared.Select(s=>new{Key=Key(s.Name),LiveBookings=0,Bookings=0,Ticket=false})).Where(x=>x.Key.Length>=2).GroupBy(x=>x.Key).OrderByDescending(g=>g.Sum(x=>x.LiveBookings)).ThenByDescending(g=>g.Sum(x=>x.Bookings)).ThenByDescending(g=>g.Any(x=>x.Ticket)).ThenBy(g=>g.Key,StringComparer.Ordinal).Take(4).Select(g=>g.Key).ToHashSet();
 var keepTicketIds=activeTickets.Where(s=>keys.Contains(Key(s.Name))).GroupBy(s=>Key(s.Name)).Select(g=>g.OrderByDescending(s=>s.LiveBookings).ThenByDescending(s=>s.Bookings).ThenByDescending(s=>s.Published).ThenBy(s=>s.Id).First().Id).ToArray();
 var keepLabelPositions=declared.Where(s=>keys.Contains(Key(s.Name))).GroupBy(s=>Key(s.Name)).Select(g=>g.Min(s=>s.Position)).ToArray();
 return new {branchId=b.Id,branchName=b.Name,retainedCanonicalNames=keys.Order().ToArray(),retainTicketIds=keepTicketIds,archiveTicketIds=activeTickets.Where(s=>!keepTicketIds.Contains(s.Id)).Select(s=>s.Id).ToArray(),retainDeclaredPositions=keepLabelPositions,archiveDeclared=declared.Where(s=>!keepLabelPositions.Contains(s.Position)).ToArray()};
}).ToArray();
var fingerprint=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{branches,tickets,labels})));
if(args.Contains("--apply"))
{
 if(reviewed!.RootElement.GetProperty("fingerprint").GetString()!=fingerprint)throw new InvalidOperationException("Catalog changed after the report. Re-audit before applying.");
 using var backup=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"database-backup.json")));
 if(!backup.RootElement.GetProperty("verified").GetBoolean())throw new InvalidOperationException("Verified backup required.");
 var pending=(await db.Database.GetPendingMigrationsAsync()).ToArray();
 if(pending.Length!=1||!pending[0].EndsWith("_CatalogImagesAndCombinedCapacity",StringComparison.Ordinal))throw new InvalidOperationException("Exactly the reviewed integration migration must be pending.");
 var assembly=db.GetService<IMigrationsAssembly>();var migration=assembly.CreateMigration(assembly.Migrations[pending[0]],"Microsoft.EntityFrameworkCore.SqlServer");
 if(migration.UpOperations.Any(o=>o is not(AddColumnOperation or CreateIndexOperation or AddForeignKeyOperation or AddCheckConstraintOperation or SqlOperation)))throw new InvalidOperationException("Unrelated/destructive migration operation rejected.");
 if(migration.UpOperations.OfType<SqlOperation>().Any(o=>System.Text.RegularExpressions.Regex.IsMatch(o.Sql,@"\b(DELETE\s+FROM|DROP\s+(TABLE|COLUMN)|TRUNCATE\s+TABLE)\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase)))throw new InvalidOperationException("Destructive SQL rejected.");
 await File.WriteAllTextAsync(Path.Combine(folder,"migration-review.json"),JsonSerializer.Serialize(new{migration=pending[0],operations=migration.UpOperations.Select(o=>o.GetType().Name),destructiveOperations=0,reviewed=true},new JsonSerializerOptions{WriteIndented=true}));
 async Task<Dictionary<string,string>> ProtectedHashes()
 {
  var result=new Dictionary<string,string>();
  foreach(var table in new[]{"Bookings","JobApplications","VisitReviews","BookingEvents","ExamAnswers","ExamEvents","InterviewEvents","JobOfferEvents"})
  {
   var columns=await db.Database.SqlQuery<string>($"SELECT c.name AS [Value] FROM sys.tables t JOIN sys.indexes i ON i.object_id=t.object_id AND i.is_primary_key=1 JOIN sys.index_columns k ON k.object_id=i.object_id AND k.index_id=i.index_id JOIN sys.columns c ON c.object_id=k.object_id AND c.column_id=k.column_id WHERE t.name={table} ORDER BY k.key_ordinal").ToArrayAsync();
   if(columns.Length==0)throw new InvalidOperationException("Protected table has no deterministic primary key.");
   var order=string.Join(",",columns.Select(c=>"["+c.Replace("]","]]")+"]"));
   // Table identifiers are the fixed whitelist above; PK identifiers are read
   // from sys.columns and bracket-escaped. No request/user text enters this SQL.
   var snapshotSql="SELECT (SELECT * FROM dbo.["+table+"] ORDER BY "+order+" FOR JSON PATH,INCLUDE_NULL_VALUES) AS [Value]";
   var json=await db.Database.SqlQueryRaw<string>(snapshotSql).SingleAsync();
   result[table]=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json??"null")));
  }
  return result;
 }
 var protectedBefore=await ProtectedHashes();
 // Migrate the physical final model, retaining the exact same readiness interceptor.
 await using(var schema=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(cs,o=>o.CommandTimeout(300)).AddInterceptors(new Consolidation136ReadinessInterceptor()).Options,new Consolidation136Settings(false,false,true)))
  await schema.Database.MigrateAsync();
 var protectedAfter=await ProtectedHashes();
 if(protectedBefore.Any(x=>protectedAfter[x.Key]!=x.Value))throw new InvalidOperationException("Protected workflow data changed; investigate before continuing.");
 var actualArchivedBranches=await db.Set<Branch>().AsNoTracking().Where(b=>archiveBranches.Select(x=>x.Id).Contains(b.Id)&&!b.Active&&!b.IsDeleted).CountAsync();
 var actualActiveTickets=await db.Set<TicketService>().AsNoTracking().CountAsync(s=>s.Active&&!s.IsRemoved);
 var activeLabels=await db.Set<BranchDeclaredService>().CountAsync();
 var maxBranches=await db.Set<Branch>().Where(b=>b.Active&&!b.IsDeleted).GroupBy(b=>b.OrganizationId).Select(g=>g.Count()).DefaultIfEmpty().MaxAsync();
 var counts=new{branches=await db.Set<Branch>().CountAsync(),ticketServices=await db.Set<TicketService>().CountAsync(),declaredServices=await db.Set<BranchDeclaredService>().IgnoreQueryFilters().CountAsync(),activeBranches=await db.Set<Branch>().CountAsync(b=>b.Active&&!b.IsDeleted),activeTickets=actualActiveTickets,activeDeclared=activeLabels,archivedBranches=actualArchivedBranches,maxBranches};
 if(actualArchivedBranches!=archiveBranches.Length||actualActiveTickets!=tickets.Count(s=>s.Active&&!s.Removed)-servicePlans.Sum(p=>p.archiveTicketIds.Length)||activeLabels!=labels.Length-servicePlans.Sum(p=>p.archiveDeclared.Length)||maxBranches>2)throw new InvalidOperationException("Applied reconciliation differs from the reported plan.");
 await File.WriteAllTextAsync(Path.Combine(folder,"applied-result.json"),JsonSerializer.Serialize(new{applied=true,utc=DateTimeOffset.UtcNow,migration=pending[0],counts,protectedBefore,protectedAfter,workflowRowsUnchanged=true,permanentDeletes=0,readinessPreserved=true},new JsonSerializerOptions{WriteIndented=true}));
 Console.WriteLine(JsonSerializer.Serialize(new{applied=true,counts,workflowRowsUnchanged=true,permanentDeletes=0}));return;
}
var plan=new{utc=DateTimeOffset.UtcNow,database="Wusool_Dev",fingerprint,policy="2 active branches per organization; 4 canonical service names TOTAL per branch; collapse space/tab/CR/LF/NBSP and compare invariant lowercase; duplicate representations count once; retain one active row per kind/name",ranking="existing live bookings, then recorded booking/review references, published complete branches, oldest branch, stable IDs; service booking references then ticket-backed names then canonical ordinal name",counts=new{organizations=await db.Set<Organization>().CountAsync(),branches=branches.Length,activeBranches=branches.Count(b=>b.Active&&!b.Deleted),ticketServices=tickets.Length,activeTicketServices=tickets.Count(s=>s.Active&&!s.Removed),declaredServices=labels.Length,catalogServices=await db.Set<CatalogService>().CountAsync(),archiveBranches=archiveBranches.Length,archiveTicketServices=servicePlans.Sum(p=>p.archiveTicketIds.Length),archiveDeclaredServices=servicePlans.Sum(p=>p.archiveDeclared.Length)},archiveBranches,servicePlans,branches,tickets,labels,media=await db.MediaAssets.AsNoTracking().Select(m=>new{m.Id,m.StorageKey,m.ContentType,m.Length,m.AvailabilityState,hasSqlBytes=db.PrivateStoredFiles.Any(f=>f.StorageKey==m.StorageKey)}).ToArrayAsync(),cv=await db.UserCvDocuments.AsNoTracking().Select(c=>new{c.Id,c.IsCurrent,c.StorageKey,hasSqlBytes=db.PrivateStoredFiles.Any(f=>f.StorageKey==c.StorageKey)}).ToArrayAsync()};
await File.WriteAllTextAsync(Path.Combine(folder,"affected-records-before.json"),JsonSerializer.Serialize(plan,new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine(JsonSerializer.Serialize(new{plan.counts,plan.fingerprint,missingSqlMedia=plan.media.Count(m=>m.StorageKey!=null&&!m.hasSqlBytes),missingSqlCurrentCv=plan.cv.Count(c=>c.IsCurrent&&!c.hasSqlBytes),affectedBranchesWithLiveBookings=archiveBranches.Count(b=>b.LiveBookings>0),affectedServicesWithLiveBookings=tickets.Count(s=>s.LiveBookings>0&&servicePlans.Any(p=>p.archiveTicketIds.Contains(s.Id)))}));
static string Key(string value){var s=value.Replace('\t',' ').Replace('\r',' ').Replace('\n',' ').Replace('\u00a0',' ').Trim();while(s.Contains("  ",StringComparison.Ordinal))s=s.Replace("  "," ",StringComparison.Ordinal);return s.ToLowerInvariant();}
record BranchRow(Guid Id,Guid Organization,string Name,bool Active,bool Deleted,bool Published,bool Complete,DateTimeOffset? Created,Guid Version,int Bookings,int LiveBookings,int Reviews);
record TicketRow(Guid Id,Guid Branch,Guid Organization,string Name,bool Active,bool Removed,bool Published,string Status,Guid Version,int Bookings,int LiveBookings);
record LabelRow(Guid Branch,int Position,string Name);
