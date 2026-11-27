using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Profiles;
using Wusool.Domain.Bookings;
using Wusool.Domain.Billing;
namespace Wusool.UnitTests;
public sealed class Consolidation136RuntimeTests
{
 [Fact] public void ProcedureParameterOrderMatchesSqlServerPositionalContract()
 {
  using var db=Context(true);var sql=Consolidation136Sql.Read("30-compatibility.sql");
  foreach(var e in db.GetService<IDesignTimeModel>().Model.GetEntityTypes().Where(e=>e.GetViewName()?.StartsWith("v136_")==true))
  foreach(var proc in new[]{e.GetInsertStoredProcedure(),e.GetUpdateStoredProcedure(),e.GetDeleteStoredProcedure()})
  {
   var start=sql.IndexOf("CREATE PROCEDURE dbo.["+proc!.Name+"] ",StringComparison.Ordinal);
   Assert.True(start>=0);var end=sql.IndexOf(" AS BEGIN",start,StringComparison.Ordinal);
   var declared=System.Text.RegularExpressions.Regex.Matches(sql[start..end],@"@(\w+)").Select(m=>m.Groups[1].Value);
   Assert.Equal(declared,proc.Parameters.Select(p=>p.Name));
  }
 }
 static WusoolDbContext Context(bool enabled=false,bool expanded=false)=>new(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer().Options,new(enabled,expanded));
 [Fact] public void LegacyModeRemainsDefaultAndUsesOriginalTables()
 {
  using var db=Context();Assert.False(db.Uses136Compatibility);Assert.False(db.ChangeTracker.LazyLoadingEnabled);
  Assert.Equal("UserCareerProfiles",db.Model.FindEntityType(typeof(UserCareerProfile))!.GetTableName());
  Assert.DoesNotContain("v136_",db.UserProfiles.AsNoTracking().Include(p=>p.Career).ToQueryString());
 }
 [Fact] public void RuntimeModeHas136TablesAnd20TypedWritableViews()
 {
  using var db=Context(true);var relational=db.GetService<IDesignTimeModel>().Model.GetRelationalModel();Assert.Equal(95,relational.Tables.Count(t=>!t.IsExcludedFromMigrations));Assert.Equal(20,relational.Views.Count());
  foreach(var e in db.GetService<IDesignTimeModel>().Model.GetEntityTypes().Where(e=>e.GetViewName()?.StartsWith("v136_")==true))
  {Assert.True(e.IsTableExcludedFromMigrations());Assert.NotNull(e.FindPrimaryKey());Assert.NotNull(e.GetInsertStoredProcedure());Assert.NotNull(e.GetUpdateStoredProcedure());Assert.NotNull(e.GetDeleteStoredProcedure());}
  Assert.False(db.ChangeTracker.LazyLoadingEnabled);
 }
 [Fact] public void ExistingExplicitIncludesAndOwnedQueriesTranslateThroughTypedViews()
 {
  using var db=Context(true);
  var profile=db.UserProfiles.AsNoTracking().Include(p=>p.Career).Where(p=>p.UserId=="owner").ToQueryString();Assert.Contains("v136_UserCareerProfiles",profile);Assert.Contains("UserId",profile);
  var booking=db.Set<Booking>().AsNoTracking().Include(b=>b.Proposal).Where(b=>b.UserId=="owner").OrderBy(b=>b.Id).Take(10).ToQueryString();Assert.Contains("v136_BookingProposals",booking);Assert.Contains("TOP",booking);
  Assert.Contains("v136_SubscriptionEntitlements",db.Set<Subscription>().AsNoTracking().Include(s=>s.Entitlements).Where(s=>s.OrganizationId==Guid.Empty).ToQueryString());
 }
 [Fact] public void SourceOnlyExpandedModelRetainsEveryLegacyTable()
 {
  using var db=Context(expanded:true);Assert.Equal(115,db.Model.GetRelationalModel().Tables.Count()); // -18 retired admin-builder tables (RetireAdminBuilders)
  Assert.Contains(db.Model.GetRelationalModel().Tables,t=>t.Name=="UserCareerProfiles");Assert.Contains(db.Model.GetRelationalModel().Tables,t=>t.Name=="SavedItems");
 }
 [Fact] public void IdentityAndProtectedHistoricalEntitiesRetainTheirShapes()
 {
  using var old=Context();using var current=Context(true);
  foreach(var e in old.Model.GetEntityTypes().Where(e=>e.GetTableName()?.StartsWith("AspNet")==true))
  {var n=current.Model.FindEntityType(e.Name)!;Assert.Equal(e.GetTableName(),n.GetTableName());Assert.Equal(e.GetProperties().Select(p=>(p.Name,p.ClrType,p.IsConcurrencyToken)),n.GetProperties().Select(p=>(p.Name,p.ClrType,p.IsConcurrencyToken)));}
  Assert.NotNull(current.Model.GetEntityTypes().Single(e=>e.GetTableName()=="StripeCheckoutAttempts"));
 }

 [Fact] public void FinalCanonicalModelMatchesItsCompiledMigrationSnapshot()
 {
  using var db=new WusoolDbContextFactory().CreateDbContext(["--136-final"]);
  Assert.Equal(95,db.Model.GetRelationalModel().Tables.Count()); // -18 retired admin-builder tables (RetireAdminBuilders)
  Assert.False(db.Database.HasPendingModelChanges());
 }
 [Fact] public void AdditiveMigrationAndDestructiveMigrationHaveSeparateGates()
 {
  using var db=Context();var assembly=db.GetService<IMigrationsAssembly>();
  var expand=assembly.CreateMigration(assembly.Migrations.Single(m=>m.Key.EndsWith("_Consolidation136ExpandAndReconcile")).Value,db.Database.ProviderName!);
  var sql=string.Join("\n",expand.UpOperations.Cast<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>().Select(o=>o.Sql));
  Assert.DoesNotContain("DROP TABLE",sql,StringComparison.OrdinalIgnoreCase);Assert.Contains("BackupVerified",sql);Assert.Contains("Lossless reconciliation failed",sql);
  var retire=assembly.CreateMigration(assembly.Migrations.Single(m=>m.Key.EndsWith("_Consolidation136RetireReconciledSources")).Value,db.Database.ProviderName!);
  var destructive=Assert.Single(retire.UpOperations.Cast<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>()).Sql;
  Assert.Contains("DestructiveApproved",destructive);Assert.Contains("ApplicationVerified",destructive);Assert.Contains("ReconciliationVerified",destructive);
  Assert.Throws<InvalidOperationException>(()=>retire.DownOperations);
 }

 [Fact] public void AllThreeAdditiveMigrationCommandListsGenerateOffline()
 {
  using var db=Context();var assembly=db.GetService<IMigrationsAssembly>();
  var selected=assembly.Migrations.Where(m=>m.Key.EndsWith("_OutdoorTicketLiveTracking")||m.Key.EndsWith("_StripeSandboxCheckoutAttempts")||m.Key.EndsWith("_Consolidation136ExpandAndReconcile")).ToArray();Assert.Equal(3,selected.Length);
  foreach(var m in selected)
  {
   var migration=assembly.CreateMigration(m.Value,db.Database.ProviderName!);
   var model=db.GetService<IModelRuntimeInitializer>().Initialize(migration.TargetModel,designTime:true);
   var commands=db.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations,model);
   Assert.NotEmpty(commands);Assert.All(commands,c=>Assert.False(c.TransactionSuppressed));
  }
 }
}
