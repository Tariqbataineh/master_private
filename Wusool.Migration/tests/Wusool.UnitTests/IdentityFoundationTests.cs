using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Infrastructure;
using Wusool.Infrastructure.Persistence;

namespace Wusool.UnitTests;

public sealed class IdentityFoundationTests
{
    [Fact]
    public void DesignTimeModel_UsesSqlServerAndApprovedIdentityProfileTables_WithoutAConnection()
    {
        using var context = new WusoolDbContextFactory().CreateDbContext([]);
        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", context.Database.ProviderName);
        Assert.Null(context.Database.GetConnectionString());
        var tables = context.Model.GetEntityTypes().Select(entity => entity.GetTableName()).ToArray();
        Assert.NotEmpty(tables);
        var businessTables=new[]{"UserProfiles","UserCareerProfiles","UserCvDocuments","PrivateStoredFiles","Organizations","Branches","CatalogServices","BranchServices","OrganizationMemberships","MembershipBranches","UserSavedPlaces","UserNotifications","AuditEvents","Subscriptions","SubscriptionEntitlements","SubscriptionGrantHistory","SupportRequests","UserPreferences","UserRegistrations","OrganizationRegistrationRequests"};
        var managementTables=new[]{"BranchDeclaredServices","OperatingSchedules","WeeklyHours","OperatingPeriods","SpecialHours","SpecialOperatingPeriods","ClosedDates","HoursChangeRequests","TicketServices","TicketRequiredDocuments","OrganizationNotifications"};
        var moduleTables=context.Model.GetEntityTypes().Where(e=>e.ClrType.Namespace?.StartsWith("Wusool.Domain.Schema.",StringComparison.Ordinal)==true).Select(e=>e.GetTableName()).ToHashSet();
        Assert.Equal(71,moduleTables.Count); // -18 retired admin-builder tables (RetireAdminBuilders), -7 MergeActivityEventsAndUserPreferences, -1 RetireOrganizationDocuments
        Assert.Equal(110,tables.Distinct().Count()); // -18 retired admin-builder tables (RetireAdminBuilders), -7 MergeActivityEventsAndUserPreferences, -1 RetireOrganizationDocuments
        Assert.All(tables, table => Assert.True(table!.StartsWith("AspNet") || businessTables.Contains(table)||managementTables.Contains(table)||new[]{"Bookings","BookingEvents","BookingProposals","AccountSessions","OutdoorTrackingSessions"}.Contains(table)||moduleTables.Contains(table)));
        Assert.Contains("AspNetUsers", tables);
        Assert.Contains("AspNetRoles", tables);
        Assert.All(context.GetService<IDesignTimeModel>().Model.GetEntityTypes(),
            entity => Assert.Empty(entity.GetSeedData()));
    }

    [Fact]
    public void DependencyInjection_RegistersIdentityAndRequiresExplicitDatabaseConfiguration()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(new ConfigurationBuilder().Build());
        Assert.Contains(services, service => service.ServiceType == typeof(IUserStore<IdentityUser>));
        Assert.Contains(services, service => service.ServiceType == typeof(IRoleStore<IdentityRole>));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var exception = Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<WusoolDbContext>());
        Assert.Contains("ConnectionStrings__Wusool", exception.Message);
    }

    [Fact]
    public void MigrationSnapshot_MatchesCurrentIdentityModel()
    {
        // The latest snapshot describes approved final physical storage; legacy and
        // runtime compatibility models deliberately retain source entity mappings.
        using var context = new WusoolDbContextFactory().CreateDbContext(["--136-final"]);
        Assert.False(context.Database.HasPendingModelChanges());
        Assert.Equal(35, context.Database.GetMigrations().Count()); // +RetireAdminBuilders, +RetireUnusedTables, +LocalizedTextAddressCity, +RetireImportProvenanceAndUnusedIdentity, +MergeActivityEventsAndUserPreferences
        Assert.Contains("20261103172950_OrganizationFloorDeclarationsAndMediaAuthoring",context.Database.GetMigrations());
        Assert.Contains("20261103114708_OrganizationPersonalNotificationPreferences", context.Database.GetMigrations());
        Assert.Contains("20261103121449_ServiceScopedOperatingSchedules", context.Database.GetMigrations());
        Assert.Contains("20261101094025_AccountOrganizationRegistrationRequests",context.Database.GetMigrations());
    }
}


