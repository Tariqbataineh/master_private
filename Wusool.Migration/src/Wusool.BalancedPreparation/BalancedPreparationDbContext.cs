using System.Data.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Design;
using Wusool.Infrastructure.Persistence;
namespace Wusool.BalancedPreparation;

// Intentionally absent from Web DI and referenced only by offline tooling/tests.
// This context cannot connect or save, even if someone supplies a connection string.
public class BalancedPreparationDbContext : IdentityDbContext<IdentityUser,IdentityRole,string>
{
 public BalancedPreparationDbContext(DbContextOptions options):base(options) { ChangeTracker.LazyLoadingEnabled=false; }
 protected virtual bool RetainLegacy => true;
 protected override void OnConfiguring(DbContextOptionsBuilder options) => options.AddInterceptors(new NoDatabaseExecution(),new NoCommands());
 protected override void OnModelCreating(ModelBuilder b) { base.OnModelCreating(b);WusoolDbContext.ConfigureBusinessModel(b,true);FreezeHistoricalMediaModel(b);BalancedModel.Configure(b,RetainLegacy); }
 // These are immutable, non-executable historical migration plans, not runtime models.
 private static void FreezeHistoricalMediaModel(ModelBuilder b)
 {
  b.Ignore<Wusool.Domain.Profiles.PrivateStoredFile>();
  var media=b.Entity<Wusool.Domain.Schema.Catalog.MediaAsset>();
  foreach(var fk in media.Metadata.GetForeignKeys().Where(f=>f.Properties.Any(p=>p.Name.StartsWith("Catalog",StringComparison.Ordinal))).ToArray())media.Metadata.RemoveForeignKey(fk);
  foreach(var index in media.Metadata.GetIndexes().Where(i=>i.Properties.Any(p=>p.Name.StartsWith("Catalog",StringComparison.Ordinal))).ToArray())media.Metadata.RemoveIndex(index);
  foreach(var name in new[]{"CatalogOrganizationId","CatalogBranchId","CatalogTicketServiceId","CatalogDeclaredPosition","CatalogServiceId"})media.Ignore(name);
  b.Entity<Wusool.Domain.Catalog.BranchDeclaredService>().HasQueryFilter((System.Linq.Expressions.Expression<Func<Wusool.Domain.Catalog.BranchDeclaredService,bool>>?)null).Ignore(x=>x.IsArchived);
  foreach(var constraint in media.Metadata.GetCheckConstraints().Where(c=>c.Name is "CK_MediaAssets_CatalogScope" or "CK_MediaAssets_OrganizationServiceScope").ToArray())media.Metadata.RemoveCheckConstraint(constraint.Name!);
 }
 public override int SaveChanges(bool acceptAllChangesOnSuccess)=>throw Disabled();
 public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,CancellationToken cancellationToken=default)=>throw Disabled();
 internal static InvalidOperationException Disabled()=>new("Phase A is offline preparation only. Database execution and activation require separate approval.");
 private sealed class NoCommands:DbCommandInterceptor
 {
  public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result)=>throw Disabled();
  public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default)=>throw Disabled();
  public override InterceptionResult<int> NonQueryExecuting(DbCommand command,CommandEventData eventData,InterceptionResult<int> result)=>throw Disabled();
  public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<int> result,CancellationToken cancellationToken=default)=>throw Disabled();
  public override InterceptionResult<object> ScalarExecuting(DbCommand command,CommandEventData eventData,InterceptionResult<object> result)=>throw Disabled();
  public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<object> result,CancellationToken cancellationToken=default)=>throw Disabled();
 }
 private sealed class NoDatabaseExecution:DbConnectionInterceptor
 {
  public override InterceptionResult ConnectionOpening(DbConnection connection,ConnectionEventData eventData,InterceptionResult result)=>throw Disabled();
  public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,ConnectionEventData eventData,InterceptionResult result,CancellationToken cancellationToken=default)=>throw Disabled();
 }
}
public sealed class BalancedFinalDbContext(DbContextOptions<BalancedFinalDbContext> options):BalancedPreparationDbContext(options)
{ protected override bool RetainLegacy=>false; }
public sealed class BalancedPreparationFactory:IDesignTimeDbContextFactory<BalancedPreparationDbContext>
{
 public BalancedPreparationDbContext CreateDbContext(string[] args)=>new(new DbContextOptionsBuilder<BalancedPreparationDbContext>().UseSqlServer().Options);
}
public sealed class BalancedFinalFactory:IDesignTimeDbContextFactory<BalancedFinalDbContext>
{
 public BalancedFinalDbContext CreateDbContext(string[] args)=>new(new DbContextOptionsBuilder<BalancedFinalDbContext>().UseSqlServer().Options);
}
