using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wusool.Tests;

namespace Wusool.IntegrationTests;

public sealed class StartupTests(FoundationWebFactory factory) : IClassFixture<FoundationWebFactory>
{
    [Theory]
    [InlineData("/", "Wusool foundation")]
    [InlineData("/health", "Healthy")]
    public async Task StartupAndLiveness_WorkWithoutADatabase(string path, string content)
    {
        using var client = factory.CreateHttpsClient();
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(content, await response.Content.ReadAsStringAsync());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task HttpRequests_RedirectToHttps()
    {
        using var client = factory.CreateHttpsClient();
        var response = await client.GetAsync("http://localhost/health");
        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("https", response.Headers.Location?.Scheme);
    }

    [Fact]
    public async Task ProtectedMvcPage_UsesExistingLoginDestination()
    {
        using var client = factory.CreateHttpsClient();
        var response = await client.GetAsync("/foundation-page");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/visitor/html/login.html?returnTo=", response.Headers.Location!.ToString());
    }

    [Fact]
    public void SecurityServices_AreRegisteredWithoutRolePolicies()
    {
        var auth = factory.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;
        Assert.NotNull(auth.FallbackPolicy);
        Assert.Empty(auth.FallbackPolicy.AuthenticationSchemes);
        var cookies = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        Assert.True(cookies.Cookie.HttpOnly);
        Assert.Equal(Microsoft.AspNetCore.Http.CookieSecurePolicy.Always, cookies.Cookie.SecurePolicy);
        Assert.Equal("__Host-Wusool.Auth", cookies.Cookie.Name);
        var antiforgery = factory.Services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value;
        Assert.Equal("X-CSRF-TOKEN", antiforgery.HeaderName);
    }

    [Fact]
    public async Task ProductionResponses_IncludeHsts()
    {
        using var client = factory.CreateHttpsClient();
        // HSTS intentionally excludes loopback hosts by framework default.
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Host = "wusool.example";
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }
}
