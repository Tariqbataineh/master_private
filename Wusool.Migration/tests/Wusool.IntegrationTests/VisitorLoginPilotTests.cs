using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Web.Configuration;

namespace Wusool.IntegrationTests;

public sealed class VisitorLoginPilotTests
{
    [Fact]
    public async Task DisabledMode_PreservesExactDocument_AndDoesNotPublishPilotAsset()
    {
        using var factory = new PilotFactory("Development", false);
        using var client = factory.Browser();
        var root = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var response = await client.GetStringAsync("/visitor/html/login.html?VisitorLoginIntegration:Enabled=true&returnTo=https://evil.example");
        Assert.Equal(LegacyFrontendIsolation.Document(await File.ReadAllTextAsync(Path.Combine(root, "Views/Public/login.html"))), response);
        Assert.NotEqual(HttpStatusCode.OK, (await client.GetAsync(VisitorLoginIntegration.Asset)).StatusCode);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Testing")]
    public void EnabledOutsideDevelopment_FailsStartup(string environment)
    {
        using var factory = new PilotFactory(environment, true);
        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("permitted only in Development", error.ToString());
    }

    [Fact]
    public async Task EnabledPage_HasExactlyApprovedScriptDifferences_AndSameCsp()
    {
        using var factory = new PilotFactory("Development", true);
        using var client = factory.Browser();
        var response = await client.GetAsync("/visitor/html/login.html?returnTo=%2Fuser%2Fhtml%2Fuser-dashboard.html");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(1, html.Split("src=\"" + VisitorLoginIntegration.Asset + "\"").Length - 1);
        Assert.DoesNotContain("src=\"../js/login.js\"", html);
        var root = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var original = await File.ReadAllTextAsync(Path.Combine(root, "Views/Public/login.html"));
        var expected = original.Replace("<script src=\"../js/login.js\"></script>", "<meta name=\"wusool-login-destination\" content=\"/user/html/user-dashboard.html\"><script src=\"" + VisitorLoginIntegration.Asset + "\"></script>");
        foreach (var runtime in new[] { "platform-runtime", "dynamic-form-runtime", "behavior-runtime", "maintenance-runtime", "error-runtime" })
            expected = expected.Replace("<script src=\"../../assets/" + runtime + ".js\"></script>", "");
        Assert.Equal(expected, html);
        Assert.Contains("script-src 'self';", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.DoesNotContain("unsafe-eval", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.DoesNotContain("location.href", await client.GetStringAsync(VisitorLoginIntegration.Asset));
    }

    [Fact]
    public async Task DestinationMetadata_IsServerSelectedEncodedAndNeverDuplicated()
    {
        using var factory = new PilotFactory("Development", true);
        using var client = factory.Browser();
        var destination = VisitorLoginIntegration.AccountSettingsDestination + "?language=ar&label=\"><script>bad</script>";
        var html = await client.GetStringAsync("/visitor/html/login.html?returnTo=" + Uri.EscapeDataString(destination));
        Assert.Contains("content=\"" + System.Text.Encodings.Web.HtmlEncoder.Default.Encode(destination) + "\"", html);
        Assert.DoesNotContain("<script>bad</script>", html);
        var duplicate = await client.GetStringAsync("/visitor/html/login.html?returnTo=" + Uri.EscapeDataString(destination) + "&returnTo=https://evil.example");
        Assert.Contains("content=\"" + VisitorLoginIntegration.DashboardDestination + "\"", duplicate);
        Assert.Equal(1, duplicate.Split("name=\"wusool-login-destination\"").Length - 1);
    }

    [Theory]
    [InlineData("/visitor/html/register.html")]
    [InlineData("/org/html/organization-login.html")]
    [InlineData("/org/html/organization-register.html")]
    [InlineData("/admin/html/admin-login.html")]
    public async Task OtherAuthenticationPages_AreUnchanged(string path)
    {
        using var factory = new PilotFactory("Development", true);
        using var client = factory.Browser();
        var root = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        Assert.Equal(LegacyFrontendIsolation.Document(await File.ReadAllTextAsync(Path.Combine(root, Wusool.Web.Configuration.PortalViewPaths.Document(path.TrimStart('/'))))), await client.GetStringAsync(path));
    }

    [Fact]
    public async Task PilotDoesNotPublishDashboards_AndApiCsrfStillApplies()
    {
        using var factory = new PilotFactory("Development", true);
        using var client = factory.Browser();
        foreach (var path in new[] { "/user/html/user-dashboard.html", "/org/html/organization-dashboard.html", "/admin/html/admin-dashboard.html" })
            Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        var rejected = await client.PostAsJsonAsync("/api/auth/login", new { email = "unused@example.invalid", password = "NeverAnAccount1_", role = "User" });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        var script = await client.GetStringAsync(VisitorLoginIntegration.Asset);
        foreach (var forbidden in new[] { "WusoolServices.login", "WusoolServices.logout", "localStorage", "sessionStorage", "indexedDB", "location.assign", "location.href" })
            Assert.DoesNotContain(forbidden, script);
    }

    [Fact]
    public void UnsafeKeyDirectory_IsRejectedWithoutCreatingIt()
    {
        var environment = new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = "Development" };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["VisitorLoginIntegration:DataProtectionKeyPath"] = Path.GetTempPath() }).Build();
        Assert.Throws<InvalidOperationException>(() => new VisitorLoginIntegration(environment, config));
    }

    private sealed class PilotFactory(string environment, bool enabled) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["VisitorLoginIntegration:Enabled"] = enabled.ToString(),
                ["AccountIntegration:Enabled"] = "false",
                ["VisitorLoginIntegration:DataProtectionKeyPath"] = "",
                ["ConnectionStrings:Wusool"] = "", ["https_port"] = "443"
            }));
            builder.ConfigureServices(services => services.AddDataProtection().UseEphemeralDataProtectionProvider());
        }
        public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions
        { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = true });
    }
}
