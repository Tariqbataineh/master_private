using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Wusool.Tests;

namespace Wusool.ContractTests;

public sealed class HttpFoundationContracts(FoundationWebFactory factory) : IClassFixture<FoundationWebFactory>
{
    [Theory]
    [InlineData("/api/FoundationProbe/protected", HttpStatusCode.Unauthorized, "UNAUTHENTICATED")]
    [InlineData("/api/FoundationProbe/forbidden", HttpStatusCode.Forbidden, "FORBIDDEN")]
    [InlineData("/api/not-implemented", HttpStatusCode.Unauthorized, "UNAUTHENTICATED")]
    public async Task ApiFailures_AreJsonWithoutLoginRedirects(string path, HttpStatusCode status, string code)
    {
        using var client = factory.CreateHttpsClient();
        var response = await client.GetAsync(path);
        Assert.Equal(status, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task AntiforgeryContract_ReturnsRequestTokenAndSecureHttpOnlyCookie()
    {
        using var client = factory.CreateHttpsClient();
        var response = await client.GetAsync("/api/auth/antiforgery");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = await response.Content.ReadFromJsonAsync<Token>();
        Assert.False(string.IsNullOrWhiteSpace(token?.RequestToken));
        var cookie = response.Headers.GetValues("Set-Cookie")
            .Single(value => value.StartsWith("__Host-Wusool.Antiforgery="));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task UnsafeApiCommands_RejectMissingCsrfToken()
    {
        using var client = factory.CreateHttpsClient();
        var response = await client.PostAsJsonAsync("/api/FoundationProbe/command", new { name = "test" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("VALIDATION_ERROR", json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ValidCsrfToken_AllowsCommand_AndModelErrorsPreserveFields()
    {
        using var client = factory.CreateHttpsClient();
        var token = await client.GetFromJsonAsync<Token>("/api/auth/antiforgery");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token!.RequestToken);
        var success = await client.PostAsJsonAsync("/api/FoundationProbe/command", new { name = "test" });
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        var invalid = await client.PostAsJsonAsync("/api/FoundationProbe/command", new { name = "" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var json = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        Assert.Equal("VALIDATION_ERROR", json.RootElement.GetProperty("code").GetString());
        Assert.True(json.RootElement.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task ApiExceptions_ReturnSafeProblemDetails()
    {
        using var client = factory.CreateHttpsClient();
        var response = await client.GetAsync("/api/FoundationProbe/failure");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("PRIVATE_EXCEPTION_DETAIL", body);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("API_ERROR", json.RootElement.GetProperty("code").GetString());
    }

    private sealed record Token(string RequestToken);
}
