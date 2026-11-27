using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace Wusool.Web.Configuration;

public sealed class VisitorLoginIntegration
{
    public const string Asset = "/migration/visitor-login-server.js";
    public const string ApplicationName = "Wusool.Migration.Development";
    public bool Enabled { get; }
    public string? KeyPath { get; }
    public string? ExistingApplicationName { get; }

    public VisitorLoginIntegration(IHostEnvironment environment, IConfiguration configuration)
    {
        Enabled = configuration.GetValue<bool>("VisitorLoginIntegration:Enabled");
        if (Enabled && !environment.IsDevelopment())
            throw new InvalidOperationException("Visitor login integration is permitted only in Development.");
        if (environment.IsDevelopment())
        {
            var path = configuration["VisitorLoginIntegration:DataProtectionKeyPath"];
            if (!string.IsNullOrWhiteSpace(path))
            {
                KeyPath = path;
                ExistingApplicationName = configuration["VisitorLoginIntegration:DataProtectionApplicationName"];
                VerifyKeyDirectory();
            }
        }
    }

    public void VerifyKeyDirectory()
    {
        if (!OperatingSystem.IsWindows()) throw new InvalidOperationException("Development key persistence requires Windows DPAPI.");
        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Wusool.Migration", "Development", "DataProtection-Keys");
        if (KeyPath is null || !string.Equals(Path.GetFullPath(KeyPath), expected, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(KeyPath))
            throw new InvalidOperationException("The verified app-specific development key directory is unavailable.");
        var current = WindowsIdentity.GetCurrent().User ?? throw new InvalidOperationException("Windows identity unavailable.");
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        for (var directory = new DirectoryInfo(KeyPath); directory is not null && directory.FullName.StartsWith(
                 Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), StringComparison.OrdinalIgnoreCase); directory = directory.Parent)
            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Reparse points are not allowed in the development key path.");
        var acl = new DirectoryInfo(KeyPath).GetAccessControl();
        var rules = acl.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToArray();
        var valid = acl.AreAccessRulesProtected && current.Equals(acl.GetOwner(typeof(SecurityIdentifier)));
        var fullControl = false;
        foreach (var rule in rules)
        {
            if (rule.AccessControlType != AccessControlType.Allow ||
                !rule.IdentityReference.Equals(current) && !rule.IdentityReference.Equals(system)) valid = false;
            if (rule.IdentityReference.Equals(current) && (rule.FileSystemRights & FileSystemRights.FullControl) == FileSystemRights.FullControl) fullControl = true;
        }
        if (!valid || !fullControl)
            throw new InvalidOperationException("Development key-directory permissions do not match the approved Windows identity boundary.");
    }

    public const string AccountSettingsDestination = "/user/html/account-settings.html";

    public const string DashboardDestination = "/user/html/user-dashboard.html";

    // Allow exact portal routes without URL normalization.
    public static string Destination(string? value)
    {
        if (string.IsNullOrEmpty(value)) return DashboardDestination;
        if (value.Any(c => char.IsControl(c) || c == '\\' || c == '#')) return DashboardDestination;
        var query = value.IndexOf('?');
        var path = query < 0 ? value : value[..query];
        if (path is not (AccountSettingsDestination or DashboardDestination)) return DashboardDestination;
        for (var i = 0; i < value.Length; i++)
            if (value[i] == '%')
            {
                if (i + 2 >= value.Length || !Uri.IsHexDigit(value[i + 1]) || !Uri.IsHexDigit(value[i + 2])) return DashboardDestination;
                i += 2;
            }
        var decoded = Uri.UnescapeDataString(value);
        if (decoded.Any(c => char.IsControl(c) || c == '\\' || c == '#' || c == '%') || decoded.Contains('\uFFFD')) return DashboardDestination;
        return value;
    }

    public string Document(string html, string? returnTo = null)
    {
        if (!Enabled) return html;
        const string original = "<script src=\"../js/login.js\"></script>";
        if (html.Split(original).Length != 2) throw new InvalidOperationException("Unexpected visitor login script structure.");
        var destination = System.Text.Encodings.Web.HtmlEncoder.Default.Encode(Destination(returnTo));
        html = html.Replace(original, $"<meta name=\"wusool-login-destination\" content=\"{destination}\"><script src=\"{Asset}\"></script>", StringComparison.Ordinal);
        foreach (var name in new[] { "platform-runtime", "dynamic-form-runtime", "behavior-runtime", "maintenance-runtime", "error-runtime" })
        {
            var tag = $"<script src=\"../../assets/{name}.js\"></script>";
            if (html.Split(tag).Length != 2) throw new InvalidOperationException("Unexpected visitor login runtime structure.");
            html = html.Replace(tag, "", StringComparison.Ordinal);
        }
        return html;
    }
}

public static class VisitorLoginIntegrationHosting
{
    public static IServiceCollection AddVisitorLoginIntegration(this IServiceCollection services)
    {
        services.AddSingleton<VisitorLoginIntegration>();
        services.AddDataProtection();
        services.AddOptions<DataProtectionOptions>().Configure<VisitorLoginIntegration>((options, pilot) =>
        {
            if (pilot.KeyPath is not null) options.ApplicationDiscriminator = pilot.ExistingApplicationName ?? VisitorLoginIntegration.ApplicationName;
        });
        services.AddOptions<KeyManagementOptions>().Configure<VisitorLoginIntegration, ILoggerFactory>((options, pilot, logs) =>
        {
            if (pilot.KeyPath is null) return;
            if (!OperatingSystem.IsWindows()) throw new InvalidOperationException("Windows DPAPI required.");
            pilot.VerifyKeyDirectory();
            options.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(pilot.KeyPath), logs);
            options.XmlEncryptor = new DpapiXmlEncryptor(false, logs);
        });
        return services;
    }

    public static void MapVisitorLoginIntegration(this WebApplication app)
    {
        // Resolve eagerly: invalid Production activation/unsafe configured keys stop startup.
        var pilot = app.Services.GetRequiredService<VisitorLoginIntegration>();
        if (pilot.Enabled)
            app.MapGet(VisitorLoginIntegration.Asset, () => Results.File(
                Path.Combine(app.Environment.WebRootPath, "migration", "visitor-login-server.js"), "text/javascript"))
                .AllowAnonymous();
    }
}
