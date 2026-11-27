using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Wusool.Tests;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.ContractTests;

public sealed class ServerAuthenticationContracts
{
    [Fact]
    public async Task LoginAndMe_ExposeOnlyEstablishedIdentityFields_WithoutRedirecting()
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync("User");
        using var client = factory.CreateHttpsClient();
        await RefreshCsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/auth/login?returnTo=https%3A%2F%2Fevil.example%2F", new { email = account.Email, password = account.Password, role = "User" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
        foreach (var result in new[] { response, await client.GetAsync("/api/auth/me?organizationId=forged&role=Admin") })
        {
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            Assert.True(result.Headers.CacheControl?.NoStore);
            using var json = JsonDocument.Parse(await result.Content.ReadAsStringAsync());
            Assert.Equal(new[] { "authenticationStatus", "email", "id", "role" }, json.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(x => x));
            Assert.Equal("authenticated", json.RootElement.GetProperty("authenticationStatus").GetString());
            Assert.Equal("User", json.RootElement.GetProperty("role").GetString());
            Assert.Equal(account.Id, json.RootElement.GetProperty("id").GetString());
        }
    }

    [Theory]
    [InlineData("/api/auth/me", "GET")]
    [InlineData("/api/auth/logout", "POST")]
    public async Task BrowserStorageFlagsAndForgedCookies_CannotAuthenticate(string path, string method)
    {
        using var factory = new AuthenticationWebFactory();
        using var client = factory.CreateHttpsClient(false);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Headers.Add("Cookie", "__Host-Wusool.Auth=forged; wusoolAdminLoggedIn=true; wusool.session.v2=forged");
        request.Headers.Add("X-Wusool-Role", "Admin");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("UNAUTHENTICATED", json.RootElement.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    public async Task LoginRejectsMissingOrInvalidCsrf(string? token)
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync("User");
        using var client = factory.CreateHttpsClient();
        if (token is not null) client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = account.Email, password = account.Password, role = "User" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("VALIDATION_ERROR", json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task LoginValidation_UsesProblemDetailsAndFieldErrors()
    {
        using var factory = new AuthenticationWebFactory();
        using var client = factory.CreateHttpsClient();
        await RefreshCsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "bad", password = "", role = "SuperAdmin" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("VALIDATION_ERROR", json.RootElement.GetProperty("code").GetString());
        Assert.Equal(3, json.RootElement.GetProperty("errors").EnumerateObject().Count());
    }

    [Fact]
    public async Task UnconfiguredSql_ReturnsExplicitUnavailable_WithoutFallbackOrSecrets()
    {
        using var factory = new FoundationWebFactory();
        using var client = factory.CreateHttpsClient();
        await RefreshCsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "test@example.invalid", password = "NotAnAccount1!", role = "User" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("AUTHENTICATION_UNAVAILABLE", json.RootElement.GetProperty("code").GetString());
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(x => x.StartsWith("__Host-Wusool.Auth=")));
    }

    [Fact]
    public async Task ProtectedPageChallenge_EncodesOriginalQuery_WithoutAcceptingExternalReturnTarget()
    {
        using var factory = new AuthenticationWebFactory();
        using var client = factory.CreateHttpsClient();
        var response = await client.GetAsync("/foundation-page?returnTo=https%3A%2F%2Fevil.example%2F&x=1");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("localhost", response.Headers.Location!.Host);
        Assert.Equal("/visitor/html/login.html", response.Headers.Location.AbsolutePath);
        Assert.Contains("returnTo=%2Ffoundation-page", response.Headers.Location.Query, StringComparison.OrdinalIgnoreCase);
    }
}
