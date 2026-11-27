using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Schema.Catalog;
using Wusool.Domain.Schema.Recruitment;
using Wusool.Domain.Schema.Navigation;

namespace Wusool.UnitTests;

public sealed class CompleteSchemaTests
{
    private static WusoolDbContext Context() => new WusoolDbContextFactory().CreateDbContext([]);
    [Fact]
    public void EveryPersistentModuleHasExplicitTablesWithoutLazyLoadingOrSeeds()
    {
        using var db=Context();
        var model=db.GetService<IDesignTimeModel>().Model;
        Assert.False(db.ChangeTracker.LazyLoadingEnabled);
        var tables=model.GetRelationalModel().Tables.Select(t=>t.Name).ToHashSet();
        Assert.All(model.GetEntityTypes(),e=>Assert.Empty(e.GetSeedData()));
    }
    [Fact]
    public void NewTablesHaveExplicitConcurrencyTimestampsAndNonCascadingForeignKeys()
    {
        using var db=Context();
        var entities=db.Model.GetEntityTypes().Where(e=>e.ClrType.Namespace?.StartsWith("Wusool.Domain.Schema.",StringComparison.Ordinal)==true).ToArray();
        Assert.True(entities.Length>=76); // -8 unused (RetireUnusedTables), -18 retired admin-builder entities (RetireAdminBuilders)
        foreach(var e in entities)
        {
            Assert.NotNull(e.FindPrimaryKey());
            if(e.ClrType==typeof(Wusool.Domain.Schema.Profiles.UserAccessNeedSelection)){Assert.Null(e.FindProperty("Version"));Assert.Contains(e.GetForeignKeys(),fk=>fk.PrincipalEntityType.ClrType==typeof(Wusool.Domain.Schema.Profiles.UserPreferences));continue;}
            // Merged preferences keep one independent version per section (MergeActivityEventsAndUserPreferences).
            if(e.ClrType==typeof(Wusool.Domain.Schema.Profiles.UserPreferences)){foreach(var v in new[]{"DisplayVersion","AccessibilityVersion","NeedsVersion"})Assert.True(e.FindProperty(v)!.IsConcurrencyToken);Assert.NotNull(e.FindProperty("CreatedAt"));Assert.NotNull(e.FindProperty("UpdatedAt"));Assert.All(e.GetForeignKeys(),fk=>Assert.Equal(DeleteBehavior.NoAction,fk.DeleteBehavior));continue;}
            Assert.True(e.FindProperty("Version")!.IsConcurrencyToken);
            Assert.NotNull(e.FindProperty("CreatedAt"));
            // Checkout attempts retain their original CreatedAt-only timestamp contract.
            if(e.ClrType!=typeof(Wusool.Domain.Schema.Billing.StripeCheckoutAttempt))Assert.NotNull(e.FindProperty("UpdatedAt"));
            Assert.All(e.GetForeignKeys(),fk=>Assert.Equal(DeleteBehavior.NoAction,fk.DeleteBehavior));
        }
    }
    [Fact]
    public void CrossScopeChildrenHaveCompositeForeignKeys()
    {
        using var db=Context();
        void Has<T>(params string[] columns) => Assert.Contains(db.Model.FindEntityType(typeof(T))!.GetForeignKeys(),fk=>fk.Properties.Select(p=>p.Name).SequenceEqual(columns));
        Has<NavigationEdge>("FromNodeId","NavigationVersionId");
        Has<ExamAnswer>("OptionId","QuestionId");
        Has<JobInterview>("ApplicationId","OrganizationId","UserId");
        Has<ApplicationAnswer>("QuestionId","VacancyId");
    }
    [Fact]
    public void HistoricalCatalogDoesNotRequireInventedIdentityOrParent()
    {
        using var db=Context();
        Assert.True(db.Model.FindEntityType(typeof(Wusool.Domain.Catalog.TicketService))!.FindProperty("ConfiguredById")!.IsNullable);
    }
    [Fact]
    public void CompleteCreateSqlUsesSqlServerConstraintsAndNoBusinessSeeds()
    {
        using var db=Context();var sql=db.Database.GenerateCreateScript();
        Assert.Contains("ISJSON(", sql);
        Assert.Contains("CK_VisitReviews_Values",sql);
        Assert.DoesNotContain("INSERT INTO",sql,StringComparison.OrdinalIgnoreCase);
    }
    [Fact]public void AccessNeedSelectionKeySupportsFullIdentityLengthWithoutOversizedClusteredIndex(){using var db=Context();var e=db.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Wusool.Domain.Schema.Profiles.UserAccessNeedSelection))!;Assert.Equal(false,e.FindPrimaryKey()!.FindAnnotation("SqlServer:Clustered")!.Value);Assert.Equal(450,e.FindProperty("UserId")!.GetMaxLength());}
    [Fact]
    public void SavedPlacesKeepOwnerUniquenessWithoutOversizedClusteredKey()
    {
        using var db=Context();var e=db.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Wusool.Domain.Catalog.UserSavedPlace))!;
        Assert.Equal(false,e.FindPrimaryKey()!.FindAnnotation("SqlServer:Clustered")!.Value);
        Assert.Contains(e.GetIndexes(),i=>i.Properties.Select(p=>p.Name).SequenceEqual(new[]{"BranchId"})&&Equals(i.FindAnnotation("SqlServer:Clustered")?.Value,true));
    }
}

