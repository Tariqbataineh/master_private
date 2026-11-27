using Wusool.Web.Configuration;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Tests;

namespace Wusool.ContractTests;

public sealed class PublicHomeContracts(FoundationWebFactory factory) : IClassFixture<FoundationWebFactory>
{
    [Fact]
    public async Task MissingBrowserFavicon_DoesNotEnterLoginRedirectLoop()
    {
        using var client = factory.CreateHttpsClient();
        var response = await client.GetAsync("/favicon.ico");
        // Served anonymously as the site icon; it must never redirect to a login page.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/x-icon", response.Content.Headers.ContentType?.MediaType);
        Assert.Null(response.Headers.Location);
    }
    [Fact]
    public async Task Home_RendersRazorViewWithScopedCsp()
    {
        using var client = factory.CreateHttpsClient();
        var response = await client.GetAsync("/visitor/html/home.html?returnJourney=1&returnTo=%2Fuser%2Fhtml%2Fmy-visits.html");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<title>", html);
        Assert.Contains("/migration/public/announcements.js", html);
        Assert.DoesNotContain("returnJourney", html);
        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("https://fonts.googleapis.com", csp);
        Assert.Contains("script-src 'self';", csp);
        var foundation = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Found, foundation.StatusCode);
        Assert.Equal("/visitor/html/home.html", foundation.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task EveryManifestAsset_IsAnonymousAndByteIdentical()
    {
        var root = factory.Server.Services
            .GetRequiredService<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>().ContentRootPath;
        var paths = JsonSerializer.Deserialize<string[]>(await File.ReadAllTextAsync(
            Path.Combine(root, "Compatibility/HomeAssets.json")))!;
        using var client = factory.CreateHttpsClient();
        foreach (var path in paths)
        {
            var response = await client.GetAsync("/" + path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var expected = await File.ReadAllBytesAsync(Path.Combine(root, "wwwroot", path));
            Assert.Equal(SHA256.HashData(expected), SHA256.HashData(await response.Content.ReadAsByteArrayAsync()));
            if (path.EndsWith(".mjs"))
                Assert.Equal("text/javascript", response.Content.Headers.ContentType?.MediaType);
        }
    }

    [Theory]
    [InlineData("/user/html/user-dashboard.html")]
    [InlineData("/org/html/organization-dashboard.html")]
    [InlineData("/admin/html/admin-dashboard.html")]
    [InlineData("/visitor/html/job-opportunities.html")]
    public async Task NewlyHostedPages_PreservePublicVersusProtectedBoundaries(string path)
    {
        using var client = factory.CreateHttpsClient();
        Assert.Equal(path.StartsWith("/visitor/",StringComparison.Ordinal)?HttpStatusCode.OK:HttpStatusCode.Redirect, (await client.GetAsync(path)).StatusCode);
    }
}


