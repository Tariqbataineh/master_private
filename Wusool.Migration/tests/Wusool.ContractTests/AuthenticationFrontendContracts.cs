using Wusool.Web.Configuration;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Tests;

namespace Wusool.ContractTests;

public sealed class AuthenticationFrontendContracts(FoundationWebFactory factory) : IClassFixture<FoundationWebFactory>
{
    [Theory]
    [InlineData("visitor/html/login.html")]
    [InlineData("visitor/html/register.html")]
    [InlineData("org/html/organization-login.html")]
    [InlineData("org/html/organization-register.html")]
    [InlineData("admin/html/admin-login.html")]
    public async Task CompiledPages_PreserveOriginalControlsAndAnonymousCsp(string path)
    {
        using var client = factory.CreateHttpsClient();
        var response = await client.GetAsync("/" + path + "?returnTo=%2Fuser%2Fhtml%2Fmy-visits.html&x=1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var expected = LegacyFrontendIsolation.Document(await File.ReadAllTextAsync(Path.Combine(root, Wusool.Web.Configuration.PortalViewPaths.Document(path))));
        var actual = await response.Content.ReadAsStringAsync();
        // Razor layouts replaced raw-document wrappers before this task. Assert
        // the actual compatibility contract: original controls/titles and scoped
        // security headers, rather than obsolete byte-for-byte shell formatting.
        var originalIds = System.Text.RegularExpressions.Regex.Matches(expected,
            @"<(?:form|input|button|select|textarea)\b[^>]*\bid=""([^""]+)""",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            .Select(m => m.Groups[1].Value).Distinct();
        foreach (var id in originalIds) Assert.Contains("id=\"" + id + "\"", actual);
        static string Title(string html) => System.Net.WebUtility.HtmlDecode(
            System.Text.RegularExpressions.Regex.Match(html,@"<title>\s*(.*?)\s*</title>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline).Groups[1].Value).Trim();
        Assert.NotEmpty(Title(actual)); Assert.Equal(Title(expected),Title(actual));
        // This Production/no-database fixture deliberately leaves account
        // integration off. Server-adapter exclusion of legacy business scripts
        // is covered by AccountCompletionTests with integration enabled.
        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("script-src 'self';", csp);
        Assert.DoesNotContain("unsafe-eval", csp);
        Assert.Equal(path.Contains("organization-register"), csp.Contains("frame-src https://www.google.com"));
        Assert.Equal(path == "visitor/html/register.html", csp.Contains("https://images.unsplash.com"));
        Assert.DoesNotContain(response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [],
            cookie => cookie.StartsWith("__Host-Wusool.Auth="));
    }

    [Fact]
    public async Task AddedAssets_AreAvailableAndByteIdenticalToHostedCopies()
    {
        var root = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var paths = JsonSerializer.Deserialize<string[]>(await File.ReadAllTextAsync(
            Path.Combine(root, "Compatibility/AuthAssets.json")))!;
        using var client = factory.CreateHttpsClient();
        foreach (var path in paths)
        {
            var response = await client.GetAsync("/" + path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine(root, "wwwroot", path))),
                SHA256.HashData(await response.Content.ReadAsByteArrayAsync()));
        }
    }

    [Fact]
    public async Task FrontendCannotAuthenticateProtectedServerEndpoints()
    {
        using var client = factory.CreateHttpsClient();
        await client.GetAsync("/admin/html/admin-login.html");
        var api = await client.GetAsync("/api/FoundationProbe/protected");
        Assert.Equal(HttpStatusCode.Unauthorized, api.StatusCode);
        foreach (var path in new[] { "/user/html/user-dashboard.html", "/org/html/organization-dashboard.html", "/admin/html/admin-dashboard.html" })
            Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task AdminScript_DoesNotInvokeSeededLogin()
    {
        using var client = factory.CreateHttpsClient();
        var script = await client.GetStringAsync("/admin/js/admin-login.js");
        Assert.DoesNotContain("await WusoolServices.seedAdmin()", script);
        Assert.Contains("Seeded administrator sign-in is disabled", script);
        Assert.DoesNotContain("Local administrator:", script);
    }
}
