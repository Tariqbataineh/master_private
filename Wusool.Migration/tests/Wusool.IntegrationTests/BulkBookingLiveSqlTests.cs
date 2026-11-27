using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Catalog;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Data;

namespace Wusool.IntegrationTests;

public sealed class BulkBookingLiveSqlTests
{
 [Fact]
 public async Task NestedNoTrackingPublicationQueryReproducesDetachedBranches_MaterializedScopeTracksThem()
 {
  await using var db=Open();await Guard(db);
  var published=CatalogReader.Published(db).Select(b=>b.Id);
  var old=await db.Set<Branch>().Where(b=>published.Contains(b.Id)).Include(b=>b.Organization).OrderBy(b=>b.Id).FirstAsync();
  Assert.Equal(EntityState.Detached,db.Entry(old).State);
  var ids=await published.ToArrayAsync();
  var corrected=await db.Set<Branch>().Where(b=>ids.Contains(b.Id)).AsTracking().Include(b=>b.Organization).OrderBy(b=>b.Id).FirstAsync();
  Assert.Equal(EntityState.Unchanged,db.Entry(corrected).State);
 }
 private sealed class VerifiedWriteRollback:Exception;
 private sealed class RollbackAfterVerifying:DbTransactionInterceptor
 {
  public bool Armed;public int Branches;public int Linked;
  public override async ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,TransactionEventData eventData,InterceptionResult result,CancellationToken ct=default)
  {
   if(!Armed)return result;
   await using var cmd=transaction.Connection!.CreateCommand();cmd.Transaction=transaction;cmd.CommandText="SELECT COUNT(*),SUM(CASE WHEN OperatingScheduleId IS NOT NULL THEN 1 ELSE 0 END) FROM Branches WHERE BookingEnabled=1 AND IsDeleted=0";
   await using var reader=await cmd.ExecuteReaderAsync(ct);Assert.True(await reader.ReadAsync(ct));Branches=reader.GetInt32(0);Linked=reader.IsDBNull(1)?0:reader.GetInt32(1);
   throw new VerifiedWriteRollback();
  }
 }
 [Fact]
 public async Task ActualBulkMutationPersistsBranchUpdatesBeforeCommit_AndRollbackPreservesEveryOriginalRow()
 {
  await using var plain=Open();await Guard(plain);
  var interceptor=new RollbackAfterVerifying();
  await using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(plain.Database.GetConnectionString()).AddInterceptors(interceptor).Options,new(true));
  var original=await db.Set<Branch>().AsNoTracking().OrderBy(b=>b.Id).Select(b=>new{b.Id,b.Version,b.BookingEnabled,b.OperatingScheduleId}).ToArrayAsync();
  var originalSchedules=await db.Set<OperatingSchedule>().CountAsync();var originalGrants=await db.Set<Wusool.Domain.Billing.Subscription>().CountAsync();var originalAudits=await db.Set<AuditEvent>().CountAsync(a=>a.Action=="bulk-booking-activation");
  var actor=await db.Users.Where(u=>u.NormalizedEmail=="TARIQBATAINEH124@GMAIL.COM"&&u.EmailConfirmed&&u.TwoFactorEnabled).Select(u=>u.Id).SingleAsync();
  var service=new BulkBookingActivation(db,TimeProvider.System);var preview=await service.PreviewAsync("published-services",default,true);Assert.True(preview.CanApply);
  await Assert.ThrowsAsync<VerifiedWriteRollback>(()=>service.ApplyAsync(actor,Guid.NewGuid(),"published-services",preview.Fingerprint,async ct=>{
   // Real fresh backup and VERIFYONLY, not a fake-success callback.
   await using var sql=new SqlConnection(db.Database.GetConnectionString());await sql.OpenAsync(ct);await using var cmd=sql.CreateCommand();cmd.CommandTimeout=180;
   cmd.CommandText="SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'))";var folder=(string)(await cmd.ExecuteScalarAsync(ct))!;
   cmd.CommandText="BACKUP DATABASE [Wusool_Dev] TO DISK=@path WITH COPY_ONLY,CHECKSUM,INIT; RESTORE VERIFYONLY FROM DISK=@path WITH CHECKSUM;";cmd.Parameters.Add("@path",SqlDbType.NVarChar,4000).Value=Path.Combine(folder,$"Wusool_Dev_bulk_regression_{Guid.NewGuid():N}.bak");await cmd.ExecuteNonQueryAsync(ct);interceptor.Armed=true;
  },default,true));
  Assert.True(interceptor.Branches>=preview.Branches);Assert.Equal(interceptor.Branches,interceptor.Linked);
  interceptor.Armed=false;db.ChangeTracker.Clear();
  Assert.Equal(original,await db.Set<Branch>().AsNoTracking().OrderBy(b=>b.Id).Select(b=>new{b.Id,b.Version,b.BookingEnabled,b.OperatingScheduleId}).ToArrayAsync());
  Assert.Equal(originalSchedules,await db.Set<OperatingSchedule>().CountAsync());Assert.Equal(originalGrants,await db.Set<Wusool.Domain.Billing.Subscription>().CountAsync());Assert.Equal(originalAudits,await db.Set<AuditEvent>().CountAsync(a=>a.Action=="bulk-booking-activation"));
 }
 [Fact]
 public async Task ExplicitlyApprovedBookingOnlyGrantsMakeRealPublishedServiceScopeReadyWithoutWriting()
 {
  await using var db=Open();await Guard(db);
  var before=await db.Set<Wusool.Domain.Billing.Subscription>().CountAsync();
  var service=new BulkBookingActivation(db,TimeProvider.System);
  var scope=await service.PreviewAsync("published-services",default,true);
  Assert.True(scope.CanApply);Assert.NotEmpty(scope.Items);Assert.All(scope.Items,b=>Assert.Empty(b.Blockers));
  foreach(var grant in scope.Grants)
  {
   Assert.Equal(await db.Set<Branch>().CountAsync(b=>b.OrganizationId==grant.OrganizationId&&!b.IsDeleted),grant.BranchLimit);
   Assert.Equal(Math.Max(1,await db.Set<OrganizationMembership>().CountAsync(m=>m.OrganizationId==grant.OrganizationId&&m.Active)),grant.OrganizationUserLimit);
   Assert.False(await db.Set<Wusool.Domain.Billing.Subscription>().AnyAsync(s=>s.OrganizationId==grant.OrganizationId));
  }
  Assert.Equal(before,await db.Set<Wusool.Domain.Billing.Subscription>().CountAsync());Assert.Empty(db.ChangeTracker.Entries());
 }
 [Fact]
 public async Task GrantApprovalCannotBeChangedBetweenPreviewAndApply()
 {
  await using var db=Open();await Guard(db);var service=new BulkBookingActivation(db,TimeProvider.System);
  var noGrant=await service.PreviewAsync("published-services",default,false);var backup=false;
  var error=await Assert.ThrowsAsync<ResourceFailure>(()=>service.ApplyAsync("unused",Guid.NewGuid(),"published-services",noGrant.Fingerprint,_=>{backup=true;throw new InvalidOperationException();},default,true));
  Assert.Equal(412,error.Status);Assert.False(backup);
 }
 private sealed class Counter:DbCommandInterceptor
 {
  public int Commands;
  public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand c,CommandEventData e,InterceptionResult<DbDataReader> result,CancellationToken ct=default){Commands++;return ValueTask.FromResult(result);}
 }
 private static WusoolDbContext Open(Counter? counter=null)
 {
  if(Environment.GetEnvironmentVariable("WUSOOL_BULK_BOOKING_SQL")!="true")throw new InvalidOperationException("Explicit live SQL opt-in required");
  var config=new ConfigurationBuilder().AddUserSecrets("wusool-migration-foundation-web").Build();var cs=config.GetConnectionString("Wusool")!;var target=new SqlConnectionStringBuilder(cs);
  if(target.InitialCatalog!="Wusool_Dev"||!target.IntegratedSecurity||!new[]{"DESKTOP-D59CRII","localhost",".","(local)"}.Contains(target.DataSource,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected target");
  var options=new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(cs);if(counter is not null)options.AddInterceptors(counter);return new(options.Options,new(true));
 }
 private static async Task Guard(WusoolDbContext db)
 {
  await db.Database.OpenConnectionAsync();await using var cmd=db.Database.GetDbConnection().CreateCommand();cmd.CommandText="SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')),DB_NAME(),(SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)";
  await using var r=await cmd.ExecuteReaderAsync();Assert.True(await r.ReadAsync());Assert.Equal("DESKTOP-D59CRII",r.GetString(0));Assert.Equal("Wusool_Dev",r.GetString(1));Assert.Equal(136,r.GetInt32(2));
 }
 [Fact]
 public async Task ActualAllBranchPreview_IsBoundedReadOnly_AndReportsEntitlementBlockers()
 {
  var count=new Counter();await using var db=Open(count);await Guard(db);
  var expected=await db.Set<Branch>().CountAsync(b=>!b.IsDeleted&&!b.Organization.IsDeleted);count.Commands=0;
  var preview=await new BulkBookingActivation(db,TimeProvider.System).PreviewAsync("all",default);
  Assert.Equal(expected,preview.Branches);Assert.Equal(preview.Branches,preview.Items.Count);Assert.InRange(count.Commands,1,15);
  Assert.False(preview.CanApply);Assert.Contains(preview.Items,r=>r.Blockers.Contains("BOOKING_ENTITLEMENT_REQUIRED"));Assert.Empty(db.ChangeTracker.Entries());
 }
 [Fact]
 public async Task BlockedBatchDoesNotStartBackupOrChangeAnyBranchServiceScheduleOrBatchAudit()
 {
  await using var db=Open();await Guard(db);var service=new BulkBookingActivation(db,TimeProvider.System);
  var before=await db.Set<Branch>().AsNoTracking().OrderBy(b=>b.Id).Select(b=>new{b.Id,b.Version,b.BookingEnabled,b.OperatingScheduleId}).ToArrayAsync();
  var oldServices=await db.Set<TicketService>().AsNoTracking().OrderBy(s=>s.Id).Select(s=>new{s.Id,s.Version,s.ConfiguredById}).ToArrayAsync();
  var oldSchedules=await db.Set<OperatingSchedule>().CountAsync();var oldAudits=await db.Set<AuditEvent>().CountAsync(a=>a.Action=="bulk-booking-activation");
  var actor=await db.Users.Where(u=>u.NormalizedEmail=="TARIQBATAINEH124@GMAIL.COM"&&u.EmailConfirmed&&u.TwoFactorEnabled).Select(u=>u.Id).SingleAsync();
  var preview=await service.PreviewAsync("all",default);Assert.False(preview.CanApply);var backupCalled=false;
  var error=await Assert.ThrowsAsync<ResourceFailure>(()=>service.ApplyAsync(actor,Guid.NewGuid(),"all",preview.Fingerprint,_=>{backupCalled=true;throw new InvalidOperationException("Backup must not be attempted for blocked input");},default));
  Assert.Equal(409,error.Status);Assert.Equal("BATCH_BLOCKED",error.Code);Assert.False(backupCalled);
  Assert.Equal(before,await db.Set<Branch>().AsNoTracking().OrderBy(b=>b.Id).Select(b=>new{b.Id,b.Version,b.BookingEnabled,b.OperatingScheduleId}).ToArrayAsync());
  Assert.Equal(oldServices,await db.Set<TicketService>().AsNoTracking().OrderBy(s=>s.Id).Select(s=>new{s.Id,s.Version,s.ConfiguredById}).ToArrayAsync());
  Assert.Equal(oldSchedules,await db.Set<OperatingSchedule>().CountAsync());Assert.Equal(oldAudits,await db.Set<AuditEvent>().CountAsync(a=>a.Action=="bulk-booking-activation"));
 }
 [Fact]
 public async Task ChangedPreviewIsRejectedBeforeBackup()
 {
  await using var db=Open();await Guard(db);
  var service=new BulkBookingActivation(db,TimeProvider.System);var called=false;
  var error=await Assert.ThrowsAsync<ResourceFailure>(()=>service.ApplyAsync("unused",Guid.NewGuid(),"all","stale",_=>{called=true;throw new InvalidOperationException();},default));
  Assert.Equal(412,error.Status);Assert.False(called);
 }
 [Fact]
 public async Task RealApplicationRejectsAnonymousBulkPreviewAndExecution()
 {
  await using(var db=Open()){await Guard(db);}
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root is not null&&!File.Exists(Path.Combine(root.FullName,"src/Wusool.Web/Wusool.Web.csproj")))root=root.Parent;Assert.NotNull(root);
  using var factory=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.UseEnvironment("Development").UseContentRoot(Path.Combine(root!.FullName,"src/Wusool.Web")));
  using var client=factory.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
  Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/admin/booking-activation/preview?scope=all")).StatusCode);
  using var response=await client.PostAsJsonAsync("/api/admin/booking-activation/apply",new{token="forged",confirmHours=true,confirmExistingServiceValues=true});Assert.Contains(response.StatusCode,new[]{HttpStatusCode.Unauthorized,HttpStatusCode.BadRequest});
 }
}
