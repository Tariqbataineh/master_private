using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Wusool.BalancedPreparation;
using Wusool.Domain.Profiles;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Communication;
using Wusool.Domain.Schema.Personalization;
using Wusool.Infrastructure.Persistence;
namespace Wusool.UnitTests;
public sealed class BalancedPreparationTests(Xunit.Abstractions.ITestOutputHelper output)
{
 private static BalancedPreparationDbContext Expanded()=>new BalancedPreparationFactory().CreateDbContext([]);
 private static BalancedFinalDbContext Final()=>new BalancedFinalFactory().CreateDbContext([]);
 private static ClaimsPrincipal Principal(string id="owner",string role="User")=>new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,id),new(ClaimTypes.Role,role)],"offline-test"));
 [Fact] public void RuntimeModelAndMigrationAssemblyRemainLegacyOnly()
 {
  using var db=new WusoolDbContextFactory().CreateDbContext([]);
  Assert.Null(db.Model.FindEntityType(typeof(SavedItem)));Assert.Null(db.Model.FindEntityType(typeof(PersonalNotification)));
  Assert.Null(db.Model.FindEntityType(typeof(UserProfile))!.FindProperty(nameof(UserProfile.CareerCity)));
  Assert.NotNull(db.Model.FindEntityType(typeof(UserProfile))!.FindNavigation("Career"));
  Assert.Equal(35,db.GetService<IMigrationsAssembly>().Migrations.Count); // +LocalizedTextAddressCity, +BranchCapacityFromSubscription, +RetireAdminBuilders, +RetireUnusedTables
  Assert.False(db.ChangeTracker.LazyLoadingEnabled);
 }
 [Fact] public void ExpandedAndFinalModelsHaveExpectedStagedTables()
 {
  using var expansion=Expanded();using var final=Final();
  var expanded=expansion.Model.GetRelationalModel().Tables.Select(t=>t.Name).ToHashSet();
  var target=final.Model.GetRelationalModel().Tables.Select(t=>t.Name).ToHashSet();
  Assert.Equal(111,expanded.Count);Assert.Equal(101,target.Count); // -8 RetireUnusedTables, -18 retired admin-builder tables (RetireAdminBuilders), -7 RetireImportProvenanceAndUnusedIdentity, -7 MergeActivityEventsAndUserPreferences, -1 RetireOrganizationDocuments
  string[] retired=["OrganizationFavorites","ServiceFavorites","TicketServiceFavorites","UserSavedPlaces","UserNotifications","AdminNotifications","UserCareerProfiles","TicketServiceWeeklyHours","TicketServiceClosedDates","TicketServiceSpecialHours"];
  Assert.Equal(retired.Order(),expanded.Except(target).Order());
  Assert.All(retired,t=>Assert.Contains(t,expanded));Assert.Contains("OrganizationNotifications",target);Assert.Contains("DeliveryOutbox",target);
  Assert.False(expansion.ChangeTracker.LazyLoadingEnabled);Assert.False(final.ChangeTracker.LazyLoadingEnabled);
 }
 [Fact] public void ExpandedCareerUsesOneTrackedAggregateAndPreservesLegacyTable()
 {
  using var db=Expanded();var e=db.Model.FindEntityType(typeof(UserProfile))!;
  Assert.Null(e.FindNavigation("Career"));Assert.True(e.FindProperty("Version")!.IsConcurrencyToken);
  Assert.Equal("City",e.FindProperty("CareerCity")!.GetColumnName());
  Assert.NotNull(db.Model.FindEntityType(typeof(LegacyCareerProfileRecord)));
  var row=new UserProfile{UserId="owner",CareerPresent=true};row.CareerCity="Amman";db.Add(row);
  Assert.Single(db.ChangeTracker.Entries());Assert.Equal("Amman",row.Career.City);
 }
 [Fact] public void RelationshipsAreTypedNonCascadingWithVersionedKeys()
 {
  using var db=Expanded();var model=db.GetService<IDesignTimeModel>().Model;
  foreach(var type in new[]{typeof(SavedItem),typeof(PersonalNotification)})
  {
   var e=model.FindEntityType(type)!;Assert.True(e.FindProperty("Version")!.IsConcurrencyToken);
   Assert.All(e.GetForeignKeys(),f=>Assert.Equal(DeleteBehavior.NoAction,f.DeleteBehavior));
   Assert.Empty(e.GetSeedData());
  }
  Assert.Equal(5,model.FindEntityType(typeof(SavedItem))!.GetForeignKeys().Count());
  Assert.Equal(new[]{"SourceKind","Id"},model.FindEntityType(typeof(PersonalNotification))!.FindPrimaryKey()!.Properties.Select(p=>p.Name));
  Assert.Equal(2,model.FindEntityType(typeof(SavedItem))!.GetCheckConstraints().Count());
 }
 [Fact] public async Task ContextCannotSaveOrOpenConnection()
 {
  using var db=Expanded();Assert.Throws<InvalidOperationException>(()=>db.SaveChanges());
  await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
  using var configured=new BalancedPreparationDbContext(new DbContextOptionsBuilder<BalancedPreparationDbContext>().UseSqlServer("Server=.;Database=NEVER_CONNECT;Integrated Security=True;TrustServerCertificate=True").Options);
  var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>configured.Database.OpenConnectionAsync());
  Assert.Contains("offline preparation",error.Message);
 }
 [Theory] [InlineData("organization")] [InlineData("catalog-service")] [InlineData("service")] [InlineData("branch")]
 public void NativeSavedItemsHaveTruthfulMetadata(string kind)
 {
  var now=DateTimeOffset.UtcNow;var row=BalancedCompatibility.Native(Principal(),kind,Guid.NewGuid(),now);
  Assert.False(row.MigratedFromLegacy);Assert.Null(row.LegacyId);Assert.Null(row.LegacyVersion);Assert.Equal(now,row.CreatedAt);
  Assert.Equal("owner",row.UserId);Assert.NotEqual(Guid.Empty,row.Version);
 }
 [Fact] public void LegacyBranchNeverInventsHistoricalDatesOrIds()
 {
  var target=Guid.NewGuid();var row=BalancedCompatibility.From(new UserSavedPlace{UserId="owner",BranchId=target},Guid.NewGuid(),Guid.NewGuid());
  Assert.True(row.MigratedFromLegacy);Assert.Null(row.CreatedAt);Assert.Null(row.UpdatedAt);Assert.Null(row.LegacyId);Assert.Null(row.LegacyVersion);Assert.Equal(target,row.BranchId);
 }
 [Fact] public void LegacyFavoritesPreserveIdentityVersionAndDates()
 {
  var old=new OrganizationFavorite{UserId="owner",OrganizationId=Guid.NewGuid(),CreatedAt=DateTimeOffset.UtcNow.AddYears(-2),UpdatedAt=DateTimeOffset.UtcNow.AddYears(-1)};
  var row=BalancedCompatibility.From(old,Guid.NewGuid());Assert.Equal(old.Id,row.LegacyId);Assert.Equal(old.Version,row.LegacyVersion);Assert.Equal(old.Version,row.Version);Assert.Equal(old.CreatedAt,row.CreatedAt);Assert.Equal(old.UpdatedAt,row.UpdatedAt);
 }
 [Fact] public void MissingLegacyFactsFailRatherThanBeingManufactured()
 {Assert.Throws<InvalidOperationException>(()=>BalancedCompatibility.From(new ServiceFavorite{UserId="owner",ServiceId=Guid.NewGuid()},Guid.NewGuid()));}
 [Fact] public void NotificationIdCollisionPreservesIndependentScopesAndMetadata()
 {
  var id=Guid.NewGuid();var now=DateTimeOffset.UtcNow;var user=BalancedCompatibility.From(new UserNotification{Id=id,OwnerId="owner",CreatedAt=now,Version=Guid.NewGuid(),BookingReference="booking"});
  var admin=BalancedCompatibility.From(new AdminNotification{Id=id,RecipientId="owner",CreatedAt=now,UpdatedAt=now,ResourceType="case"});
  Assert.Equal(id,user.Id);Assert.Equal(id,admin.Id);Assert.Equal("user",user.SourceKind);Assert.Equal("admin",admin.SourceKind);Assert.Null(user.UpdatedAt);Assert.Null(admin.BookingReference);Assert.Equal("booking",user.BookingReference);Assert.Equal("case",admin.ResourceType);
 }
 [Fact] public void NotificationReadsEnforceOwnerRoleAndStrongVersion()
 {
  var n=BalancedCompatibility.From(new UserNotification{Id=Guid.NewGuid(),OwnerId="owner",Version=Guid.NewGuid()});
  Assert.Throws<Wusool.Application.Catalog.ResourceFailure>(()=>BalancedCompatibility.MarkRead(n,Principal("foreign"),n.Version,DateTimeOffset.UtcNow));
  Assert.Throws<Wusool.Application.Catalog.ResourceFailure>(()=>BalancedCompatibility.MarkRead(n,Principal(),Guid.NewGuid(),DateTimeOffset.UtcNow));
  var old=n.Version;BalancedCompatibility.MarkRead(n,Principal(),old,DateTimeOffset.UtcNow);Assert.NotNull(n.ReadAt);Assert.NotEqual(old,n.Version);Assert.Null(n.UpdatedAt);
 }
 [Fact] public void CareerPresenceIsExplicitAndCoreEditDoesNotInventIt()
 {
  var row=BalancedProfileEdit.Create(Principal(),new Dictionary<string,string?>{{"name","Name"},{"phone","0791234567"}});Assert.False(row.CareerPresent);
  BalancedProfileEdit.Apply(row,Principal(),row.Version,new Dictionary<string,string?>{{"city",null}});Assert.True(row.CareerPresent);Assert.Null(row.CareerCity);
 }
 [Fact] public void InvalidProfileEditIsAtomicAndCannotChangeIdentityEmail()
 {
  var row=BalancedProfileEdit.Create(Principal(),new Dictionary<string,string?>{{"name","Name"},{"phone","0791234567"}});var version=row.Version;
  Assert.Throws<Wusool.Application.Profiles.ProfileFailure>(()=>BalancedProfileEdit.Apply(row,Principal(),version,new Dictionary<string,string?>{{"name","Changed"},{"email","unapproved@example.invalid"}}));Assert.Equal("Name",row.Name);Assert.Equal(version,row.Version);
 }
 [Theory] [InlineData(1)] [InlineData(10)] [InlineData(100)]
 public void BoundedScopedQueriesTranslateToSqlWithoutCareerOrLegacyJoins(int size)
 {
  using var db=Expanded();var adapter=new BalancedReadAdapter(db);
  var saved=adapter.Saved(Principal(),"service",1,size).ToQueryString();Assert.Contains("[SavedItems]",saved);Assert.Contains("OFFSET",saved);Assert.Contains("[UserId]",saved);Assert.DoesNotContain("TicketServiceFavorites",saved);
  var notice=adapter.Notifications(Principal(),"user",1,size).ToQueryString();Assert.Contains("[RecipientUserId]",notice);Assert.Contains("[SourceKind]",notice);Assert.Contains("FETCH NEXT",notice);
  var profile=adapter.Profile(Principal()).ToQueryString();Assert.DoesNotContain("JOIN",profile,StringComparison.OrdinalIgnoreCase);Assert.Contains("[CareerPresent]",profile);Assert.Contains("[City]",profile);
  Assert.Empty(db.ChangeTracker.Entries());
 }
 [Fact] public void InvalidScopeAndUnboundedPagesFailBeforeQueries()
 {
  using var db=Expanded();var a=new BalancedReadAdapter(db);
  Assert.Throws<Wusool.Application.Catalog.ResourceFailure>(()=>a.Notifications(Principal(),"admin"));
  Assert.Throws<Wusool.Application.Catalog.ResourceFailure>(()=>a.Saved(Principal(),"branch",1,101));
  Assert.Throws<Wusool.Application.Catalog.ResourceFailure>(()=>a.Saved(new ClaimsPrincipal(),"branch"));
 }
 [Fact] public void StagedMigrationsHaveExactOperationsAndGuardedRetirement()
 {
  using var db=Expanded();var migrations=db.GetService<IMigrationsAssembly>();Assert.Single(migrations.Migrations);
  var expand=migrations.CreateMigration(migrations.Migrations.Single().Value,"Microsoft.EntityFrameworkCore.SqlServer");
  Assert.Equal(2,expand.UpOperations.OfType<CreateTableOperation>().Count());Assert.Equal(13,expand.UpOperations.OfType<AddColumnOperation>().Count());Assert.Empty(expand.UpOperations.OfType<DropTableOperation>());
  Assert.Contains("SchemaApproved",Assert.IsType<SqlOperation>(expand.UpOperations[0]).Sql);
  Assert.Throws<NotSupportedException>(()=>expand.DownOperations);
  using var final=Final();var asm=final.GetService<IMigrationsAssembly>();Assert.Single(asm.Migrations);
  var retire=asm.CreateMigration(asm.Migrations.Single().Value,"Microsoft.EntityFrameworkCore.SqlServer");Assert.Equal(10,retire.UpOperations.OfType<DropTableOperation>().Count());Assert.Contains("RetireApproved",Assert.IsType<SqlOperation>(retire.UpOperations[0]).Sql);Assert.Throws<NotSupportedException>(()=>retire.DownOperations);
 }
 [Fact] public void BothStagedSnapshotsMatchTheirDesignModels()
 {
  using var expanded=Expanded();using var final=Final();
  foreach(var db in new BalancedPreparationDbContext[]{expanded,final})
  {
   var differ=db.GetService<IMigrationsModelDiffer>();var snapshot=db.GetService<IMigrationsAssembly>().ModelSnapshot!;
   var initialized=db.GetService<IModelRuntimeInitializer>().Initialize(snapshot.Model,designTime:true);
   var differences=differ.GetDifferences(initialized.GetRelationalModel(),db.GetService<IDesignTimeModel>().Model.GetRelationalModel()); Assert.True(differences.Count==0,string.Join(Environment.NewLine,differences.Select(x=>x.GetType().Name+":"+string.Join(",",x.GetType().GetProperties().Where(p=>p.PropertyType==typeof(string)).Select(p=>p.Name+"="+p.GetValue(x))))));
  }
 }
 [Fact] public void FavoriteCompatibilityProjectionUsesSqlBranchCorrelation()
 {
  using var db=Expanded();var query=new BalancedFavoritesStorage(db).Page(Principal(),1,100).ToQueryString();
  Assert.Contains("[SavedItems]",query);Assert.Contains("[TicketServices]",query);Assert.Contains("[UserId]",query);Assert.Contains("FETCH NEXT",query);Assert.Empty(db.ChangeTracker.Entries());
 }
 [Fact] public void PreparedProfileServiceRetainsExistingPublicContractAndValidationRegistry()
 {
  Assert.True(typeof(Wusool.Application.Profiles.IUserProfileService).IsAssignableFrom(typeof(BalancedUserProfileService)));
  Assert.Same(Wusool.Infrastructure.Profiles.UserProfileService.CareerFields,BalancedUserProfileService.CareerFields);
 }
 [Fact] public void CurrentAndPreparedModelsHaveNoUnexpectedRelationalChanges()
 {
  using var current=new WusoolDbContextFactory().CreateDbContext([]);using var expanded=Expanded();using var final=Final();
  var model=current.GetService<IDesignTimeModel>().Model;
  var target=expanded.GetService<IDesignTimeModel>().Model;
  var operations=expanded.GetService<IMigrationsModelDiffer>().GetDifferences(model.GetRelationalModel(),target.GetRelationalModel());
  // Runtime media persistence was added after these deliberately frozen, non-executable plans.
  var historicalMediaDifferences=operations.Where(op=>op switch
  {
   DropTableOperation d=>d.Name=="PrivateStoredFiles",
   DropColumnOperation d=>d.Table=="MediaAssets" && new[]{"CatalogOrganizationId","CatalogBranchId","CatalogTicketServiceId","CatalogDeclaredPosition","CatalogServiceId"}.Contains(d.Name) || d.Table=="BranchDeclaredServices" && d.Name=="IsArchived",
   DropForeignKeyOperation d=>d.Table=="MediaAssets" && d.Name.StartsWith("FK_MediaAssets_",StringComparison.Ordinal) && d.Name.Contains("_Catalog",StringComparison.Ordinal),
   DropIndexOperation d=>d.Table=="MediaAssets" && d.Name.StartsWith("IX_MediaAssets_Catalog",StringComparison.Ordinal),
   DropCheckConstraintOperation d=>d.Table=="MediaAssets" && new[]{"CK_MediaAssets_CatalogScope","CK_MediaAssets_OrganizationServiceScope"}.Contains(d.Name),
   _=>false
  }).ToArray();
  Assert.Equal(19,historicalMediaDifferences.Length);
  Assert.All(operations.Except(historicalMediaDifferences),op=>Assert.True(op is CreateTableOperation or CreateIndexOperation or AddColumnOperation or AddCheckConstraintOperation,op.GetType().Name));
  Assert.Equal(2,operations.OfType<CreateTableOperation>().Count());Assert.Equal(13,operations.OfType<AddColumnOperation>().Count());
  var contract=final.GetService<IMigrationsModelDiffer>().GetDifferences(target.GetRelationalModel(),final.GetService<IDesignTimeModel>().Model.GetRelationalModel());
  Assert.Equal(10,contract.Count);Assert.All(contract,op=>Assert.IsType<DropTableOperation>(op));
 }

 [Fact] public void CurrentSnapshotParityAndExistingTimestampGapDiagnostic()
 {
  using var current=new WusoolDbContextFactory().CreateDbContext([]);var design=current.GetService<IDesignTimeModel>().Model;
  var snapshot=current.GetService<IMigrationsAssembly>().ModelSnapshot!;
  var initialized=current.GetService<IModelRuntimeInitializer>().Initialize(snapshot.Model,designTime:true);
  using var physical=new WusoolDbContextFactory().CreateDbContext(["--136-final"]);
  Assert.False(current.GetService<IMigrationsModelDiffer>().HasDifferences(initialized.GetRelationalModel(),physical.GetService<IDesignTimeModel>().Model.GetRelationalModel()));
  foreach(var entity in design.GetEntityTypes().Where(e=>e.ClrType.Namespace?.StartsWith("Wusool.Domain.Schema.",StringComparison.Ordinal)==true))
  {
   if(entity.ClrType==typeof(Wusool.Domain.Schema.Profiles.UserAccessNeedSelection))continue;
   var missing=new[]{"CreatedAt","UpdatedAt"}.Where(p=>entity.FindProperty(p)==null).ToArray();
   if(missing.Length>0)
   {
    output.WriteLine("Existing model timestamp assumption gap: "+entity.ClrType.FullName+" / "+entity.GetTableName()+" / "+string.Join(",",missing));
    var previous=initialized.FindEntityType(entity.Name)!;Assert.All(missing,p=>Assert.Null(previous.FindProperty(p)));
   }
  }
 }

 [Fact] public void AdminCareerProjectionRemainsScopedAndSqlTranslated()
 {
  using var db=Expanded();var adapter=new BalancedCareerConsumers(db);
  Assert.Throws<Wusool.Application.Catalog.ResourceFailure>(()=>adapter.Accounts(Principal()));
  var sql=adapter.Accounts(Principal(role:"Admin")).ToQueryString();Assert.Contains("[City]",sql);Assert.DoesNotContain("UserCareerProfiles",sql);Assert.Contains("FETCH NEXT",sql);Assert.Contains("AspNetUserRoles",sql);
 }
 [Fact] public void RecruitmentSnapshotRetainsAllNullableCareerValues()
 {
  var profile=new UserProfile{UserId="owner",CareerPresent=true,CareerCity="Amman",CareerGpa="not numeric",CareerGraduationYear="optional text"};
  var snapshot=new Wusool.Domain.Schema.Recruitment.ApplicationProfileSnapshot();BalancedCareerConsumers.CopyCareer(profile,snapshot);
  Assert.Equal("Amman",snapshot.City);Assert.Equal("not numeric",snapshot.Gpa);Assert.Equal("optional text",snapshot.GraduationYear);Assert.Null(snapshot.University);Assert.Null(snapshot.YearsExperience);
 }

 [Fact] public async Task UserResourceCompatibilityBindsScopeBeforeAnyDatabaseOperation()
 {
  using var db=Expanded();var adapter=new BalancedUserResources(db,Principal());
  Assert.True(typeof(Wusool.Application.Catalog.IUserResources).IsAssignableFrom(adapter.GetType()));
  var failure=await Assert.ThrowsAsync<Wusool.Application.Catalog.ResourceFailure>(()=>adapter.SavedAsync("foreign",default));
  Assert.Equal(403,failure.Status);Assert.Empty(db.ChangeTracker.Entries());
 }

 [Fact] public void NativeNotificationProducerStampsOnlyNewCommandsAndPreservesScope()
 {
  var now=DateTimeOffset.UtcNow;
  var admin=new AdminNotification{RecipientId="recipient"};var mapped=BalancedNotificationProducer.New(admin,now);
  Assert.Equal(admin.Id,mapped.Id);Assert.Equal(admin.Version,mapped.Version);Assert.Equal(now,mapped.CreatedAt);Assert.Equal(now,mapped.UpdatedAt);
  var user=BalancedNotificationProducer.New(new UserNotification{Id=Guid.NewGuid(),OwnerId="recipient"},now);Assert.Equal(now,user.CreatedAt);Assert.Null(user.UpdatedAt);Assert.NotEqual(Guid.Empty,user.Version);
  Assert.Equal(default,BalancedCompatibility.From(admin).CreatedAt);
 }

}


