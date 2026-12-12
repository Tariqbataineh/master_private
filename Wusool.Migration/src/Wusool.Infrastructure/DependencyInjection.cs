using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(new Consolidation136Settings(configuration.GetValue<bool>("DatabaseArchitecture:Use136Compatibility")));
        services.AddSingleton<Wusool.Infrastructure.Persistence.DataChangeVersion>();
        services.AddDbContext<WusoolDbContext>(options =>
        {
            var connectionString = configuration.GetConnectionString("Wusool");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Configure ConnectionStrings__Wusool through environment variables " +
                    "or ConnectionStrings:Wusool through development user secrets. " +
                    "Database operations are unavailable until configured.");
            }

            options.UseSqlServer(connectionString);
        });

        services.AddIdentityCore<IdentityUser>(options => options.User.RequireUniqueEmail = true)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<WusoolDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        services.AddScoped<Wusool.Application.Profiles.IUserProfileService, Wusool.Infrastructure.Profiles.UserProfileService>();
        services.AddScoped<Wusool.Application.Profiles.IProfileFileStore, Wusool.Infrastructure.Profiles.PrivateProfileFileStore>();
        services.AddScoped<Wusool.Application.Catalog.IPublicDiscovery,Wusool.Infrastructure.Catalog.PublicDiscovery>();
        services.AddScoped<Wusool.Application.Catalog.ICatalogReader, Wusool.Infrastructure.Catalog.CatalogReader>();
        services.AddScoped<Wusool.Application.Catalog.IOrganizationPortal,Wusool.Infrastructure.Catalog.OrganizationPortal>();
        services.AddScoped<Wusool.Application.Catalog.IOrganizationOnboarding,Wusool.Infrastructure.Catalog.OrganizationOnboarding>();
        services.AddScoped<Wusool.Application.Catalog.IUserPortal, Wusool.Infrastructure.Catalog.UserPortal>();
        services.AddScoped<Wusool.Application.Catalog.IUserMedia, Wusool.Infrastructure.Catalog.UserMedia>();
        services.AddScoped<Wusool.Application.Catalog.IUserResources, Wusool.Infrastructure.Catalog.UserResources>();
        services.AddScoped<Wusool.Application.Catalog.IOrganizationAccess, Wusool.Infrastructure.Catalog.OrganizationAccess>();
        services.AddScoped<Wusool.Application.Catalog.ICatalogManagement, Wusool.Infrastructure.Catalog.CatalogManagement>();
        services.AddScoped<Wusool.Application.Catalog.IBranchHours, Wusool.Infrastructure.Catalog.BranchHours>();
        services.AddScoped<Wusool.Infrastructure.Catalog.BulkBookingActivation>();
        services.AddScoped<Wusool.Application.Catalog.ITicketServices, Wusool.Infrastructure.Catalog.TicketServices>();
        services.AddScoped<Wusool.Application.Bookings.IBookings, Wusool.Infrastructure.Catalog.Bookings>();
        services.AddScoped<Wusool.Application.Bookings.IBookingHoursImpact,Wusool.Infrastructure.Catalog.BookingHoursImpact>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<Wusool.Application.Communication.IOrganizationNotifications, Wusool.Infrastructure.Catalog.OrganizationNotifications>();
        services.AddScoped<Wusool.Application.Billing.ISubscriptions, Wusool.Infrastructure.Catalog.Subscriptions>();
        services.AddScoped<Wusool.Application.Communication.ISupportRequests, Wusool.Infrastructure.Catalog.SupportRequests>();
        services.AddScoped<Wusool.Application.Profiles.IAccessibilityPreferences, Wusool.Infrastructure.Profiles.AccessibilityPreferences>();
        services.AddScoped<Wusool.Application.Communication.IAuditReader, Wusool.Infrastructure.Catalog.AuditReader>();
        var dataProtection = services.AddDataProtection();
        // Production: keys must survive restarts and be shared by every instance, or sign-in cookies,
        // email confirmation and reset links break after a deploy. Opt-in via DataProtection:KeyPath.
        var keyPath = configuration["DataProtection:KeyPath"];
        if (!string.IsNullOrWhiteSpace(keyPath))
        {
            if (!Path.IsPathFullyQualified(keyPath))
                throw new InvalidOperationException("DataProtection:KeyPath must be an absolute directory path.");
            Directory.CreateDirectory(keyPath);
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyPath))
                .SetApplicationName(configuration["DataProtection:ApplicationName"] ?? "Wusool");
            // Windows hosts encrypt keys at rest with DPAPI (machine scope so app-pool identity changes keep working).
            if (OperatingSystem.IsWindows()) dataProtection.ProtectKeysWithDpapi(protectToLocalMachine: true);
        }
        services.AddSingleton<Wusool.Infrastructure.Profiles.ISmtpEmailTransport,Wusool.Infrastructure.Profiles.SmtpEmailTransport>();
        services.AddSingleton<Wusool.Infrastructure.Profiles.NotificationEmailStaging>();
        services.AddScoped<Wusool.Infrastructure.Profiles.NotificationEmailDelivery>();
        services.AddScoped<Wusool.Infrastructure.Profiles.OrganizationApprovalEmail>();
        services.AddScoped<Wusool.Infrastructure.Profiles.OrganizationLoginProvisioning>();
        services.AddScoped<Wusool.Infrastructure.Profiles.AdminUserInvitations>();
        services.AddSingleton<Wusool.Application.Profiles.IRegistrationEmail, Wusool.Infrastructure.Profiles.SmtpRegistrationEmail>();
        services.AddScoped<Wusool.Application.Profiles.IUserRegistration, Wusool.Infrastructure.Profiles.UserRegistrationService>();
        services.AddSingleton<Wusool.Application.Profiles.IAccountEmail, Wusool.Infrastructure.Profiles.SmtpRegistrationEmail>();
        services.AddSingleton<Wusool.Infrastructure.Payments.StripeSandboxSettings>();
        services.AddHttpClient<Wusool.Infrastructure.Payments.IStripeSandboxGateway,Wusool.Infrastructure.Payments.StripeSandboxGateway>(client=>client.Timeout=TimeSpan.FromSeconds(30)).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}).RemoveAllLoggers();
        services.AddScoped<Wusool.Infrastructure.Payments.IStripeBillingDatabaseGuard,Wusool.Infrastructure.Payments.StripeBillingDatabaseGuard>();
        services.AddScoped<Wusool.Application.Billing.IStripeBilling,Wusool.Infrastructure.Payments.StripeBilling>();
        // No role seeds, credentials or database initialization.
        return services;
    }
}
