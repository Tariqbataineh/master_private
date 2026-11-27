using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Security.Claims;
using Wusool.Tests;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

public sealed class AuthenticationTests
{
    [Theory]
    [InlineData("User")]
    [InlineData("Admin")]
    public async Task ExplicitTestAccount_UsesRealIdentityPasswordAndCookiePipeline(string role)
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync(role);
        using var client = factory.CreateHttpsClient();
        var login = await LoginAsync(client, account, role);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var cookie = login.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("__Host-Wusool.Auth="));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires=", cookie, StringComparison.OrdinalIgnoreCase);
        var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var json = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal(account.Id, json.RootElement.GetProperty("id").GetString());
        Assert.Equal(role, json.RootElement.GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/FoundationProbe/protected")).StatusCode);
        Assert.Equal(role == "Admin" ? HttpStatusCode.OK : HttpStatusCode.Forbidden,
            (await client.GetAsync("/api/FoundationProbe/admin")).StatusCode);
    }

    [Fact]
    public async Task SubmittedRole_CannotElevateStoredUser()
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync("User");
        using var client = factory.CreateHttpsClient();
        var response = await LoginAsync(client, account, "Admin");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(x => x.StartsWith("__Host-Wusool.Auth=")));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task ExtraRoleClaim_DoesNotOverrideIdentityRoleAssignment()
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync("User");
        await factory.ChangeAsync(account.Id, async (users, user) => Assert.True(
            (await users.AddClaimAsync(user, new Claim(ClaimTypes.Role, "Admin"))).Succeeded));
        using var client = factory.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, account)).StatusCode);
        var denied = await client.GetAsync("/api/FoundationProbe/admin");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Null(denied.Headers.Location);
        using var json = JsonDocument.Parse(await denied.Content.ReadAsStringAsync());
        Assert.Equal("FORBIDDEN", json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ForgedIdentifiersAndTenant_AreIgnored()
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync("User");
        using var client = factory.CreateHttpsClient();
        await RefreshCsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = account.Email, password = account.Password, role = "User",
            id = "forged", accountId = "other", organizationId = "foreign", permissions = new[] { "*" }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(account.Id, json.RootElement.GetProperty("id").GetString());
        Assert.False(json.RootElement.TryGetProperty("organizationId", out _));
        Assert.False(json.RootElement.TryGetProperty("permissions", out _));
    }

    [Fact]
    public async Task InvalidPasswords_UseIdentityLockout_WithoutAccountDisclosure()
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync("User");
        using var client = factory.CreateHttpsClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var response = await LoginAsync(client, account with { Password = "Incorrect1!" });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, account)).StatusCode);
        await factory.ChangeAsync(account.Id, async (users, user) => Assert.True(await users.IsLockedOutAsync(user)));
        var unknown = await LoginAsync(client, account with { Email = "absent@example.invalid" });
        using var json = JsonDocument.Parse(await unknown.Content.ReadAsStringAsync());
        Assert.Equal("INVALID_CREDENTIALS", json.RootElement.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("Organization")]
    [InlineData("UnapprovedRole")]
    [InlineData("User", "Admin")]
    [InlineData()]
    public async Task UnsupportedOrAmbiguousServerContext_DoesNotIssueCookie(params string[] roles)
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync(roles);
        using var client = factory.CreateHttpsClient();
        var response = await LoginAsync(client, account);
        // Portal/role mismatches are reported as generic invalid credentials (no account enumeration).
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(x => x.StartsWith("__Host-Wusool.Auth=")));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task MfaEnabledAccount_IsNotAuthenticatedByPasswordAlone()
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync("User");
        await factory.ChangeAsync(account.Id, async (users, user) => Assert.True((await users.SetTwoFactorEnabledAsync(user, true)).Succeeded));
        using var client = factory.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.Forbidden, (await LoginAsync(client, account)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Theory]
    [InlineData("stamp")]
    [InlineData("deleted")]
    [InlineData("role")]
    [InlineData("locked")]
    [InlineData("mfa")]
    public async Task ExistingCookie_IsRejectedAfterServerSecurityContextChanges(string change)
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync("User");
        using var client = factory.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, account)).StatusCode);
        await factory.ChangeAsync(account.Id, async (users, user) =>
        {
            var result = change switch
            {
                "stamp" => await users.UpdateSecurityStampAsync(user),
                "deleted" => await users.DeleteAsync(user),
                "role" => await users.RemoveFromRoleAsync(user, "User"),
                "locked" => await users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddMinutes(5)),
                _ => await users.SetTwoFactorEnabledAsync(user, true)
            };
            Assert.True(result.Succeeded);
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/FoundationProbe/protected")).StatusCode);
    }

    [Fact]
    public async Task Logout_RequiresCurrentIdentityCsrf_ThenClearsBrowserCookie()
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync("User");
        using var client = factory.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, account)).StatusCode);
        // Login used an anonymous request token; it cannot authorize a signed-in command.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        await RefreshCsrfAsync(client);
        var logout = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains(logout.Headers.GetValues("Set-Cookie"), x => x.StartsWith("__Host-Wusool.Auth=;") && x.Contains("expires=", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task CookieExpiresAfterThirtyMinutes_EvenWithIntermediateActivity()
    {
        using var factory = new AuthenticationWebFactory();
        var account = await factory.ProvisionAsync("User");
        using var client = factory.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, account)).StatusCode);
        factory.Clock.Advance(TimeSpan.FromMinutes(20));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        factory.Clock.Advance(TimeSpan.FromMinutes(11));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }
}
