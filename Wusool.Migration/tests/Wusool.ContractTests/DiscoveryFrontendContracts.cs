using Wusool.Web.Configuration;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Tests;

namespace Wusool.ContractTests;

public sealed class DiscoveryFrontendContracts(FoundationWebFactory factory) : IClassFixture<FoundationWebFactory>
{
    [Theory]
    [InlineData("accessibility-map.html", true, true)]
    [InlineData("place-details.html", false, true)]
    [InlineData("community-reviews.html", false, false)]
    public async Task ApprovedPages_PreserveDocumentQueryAndScopedCsp(string page, bool scripts, bool frames)
    {
        using var client = factory.CreateHttpsClient();
        var response = await client.GetAsync("/visitor/html/" + page + "?id=not-a-record&search=test&returnTo=%2Fuser%2Fhtml%2Fmy-visits.html");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var view = await File.ReadAllTextAsync(Path.Combine(root, PortalViewPaths.Document("visitor/html/" + page)));
        var html = await response.Content.ReadAsStringAsync();
        var title = System.Text.RegularExpressions.Regex.Match(view, @"<title>\s*(.*?)\s*</title>", System.Text.RegularExpressions.RegexOptions.Singleline).Groups[1].Value;
        Assert.False(string.IsNullOrWhiteSpace(title));
        Assert.Contains(title, html);
        // Query values are never reflected into the rendered document.
        Assert.DoesNotContain("not-a-record", html);
        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Equal(scripts, csp.Contains("https://maps.googleapis.com/maps/"));
        Assert.Equal(frames, csp.Contains("frame-src https://www.google.com/maps"));
        Assert.DoesNotContain("unsafe-eval", csp);
        Assert.DoesNotContain("https://*", csp);
    }

    [Fact]
    public async Task EveryAddedAsset_IsExplicitlyAnonymousAndByteIdentical()
    {
        var root = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var paths = JsonSerializer.Deserialize<string[]>(await File.ReadAllTextAsync(
            Path.Combine(root, "Compatibility/DiscoveryAssets.json")))!;
        using var client = factory.CreateHttpsClient();
        foreach (var path in paths)
        {
            var response = await client.GetAsync("/" + path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine(root, "wwwroot", path))),
                SHA256.HashData(await response.Content.ReadAsByteArrayAsync()));
        }
        Assert.Contains("assets/map-place-cards.css", paths);
    }

    [Fact]
    public async Task MapCapabilities_DoNotLeakToPreviousEndpoints()
    {
        using var client = factory.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.Found, (await client.GetAsync("/")).StatusCode);
        foreach (var path in new[] { "/visitor/html/home.html", "/visitor/html/login.html", "/admin/html/admin-login.html", "/api/auth/antiforgery" })
        {
            var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var csp = response.Headers.GetValues("Content-Security-Policy").Single();
            Assert.DoesNotContain("https://maps.googleapis.com/maps/", csp);
        }
    }

    [Fact]
    public async Task ProtectedPagesApisAndUnapprovedAssets_KeepAuthorizationBoundary()
    {
        using var client = factory.CreateHttpsClient();
        foreach (var path in new[] { "/user/html/explore-places.html", "/org/html/branches.html", "/admin/html/admin-dashboard.html", "/assets/not-approved.js" })
            Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync(path)).StatusCode);
        // Phase 6 adds an explicit anonymous, published-only catalog projection.
        // This factory has no database configuration: unavailable is never fake data.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/places")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/FoundationProbe/protected")).StatusCode);
    }
}
