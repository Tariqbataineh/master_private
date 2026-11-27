using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Tests;

// Explicitly provisioned synthetic accounts in process memory per test factory.
// No SQL connection, EnsureCreated, migrations, environment credentials or app seeds.
public sealed class AuthenticationWebFactory : WebApplicationFactory<Program>
{
    public TestClock Clock { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Wusool"] = "TEST_ONLY_NO_DATABASE",
                ["https_port"] = "443",
                ["AccountIntegration:Enabled"] = "false",
                ["AllowedHosts"] = "localhost"
            }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<Wusool.Web.Authentication.IAccountSessionRegistry>();
            services.AddSingleton<Wusool.Web.Authentication.IAccountSessionRegistry, TestOnlySessionRegistry>();
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.Configure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme, options => options.TimeProvider = Clock);
            services.Configure<SecurityStampValidatorOptions>(options => options.TimeProvider = Clock);
            services.RemoveAll<Wusool.Web.Configuration.IPortalMaintenance>();
            services.AddSingleton<Wusool.Web.Configuration.IPortalMaintenance,TestOnlyMaintenance>();
            services.RemoveAll<Wusool.Web.Authentication.IAuthenticationTelemetry>();
            services.AddSingleton<Wusool.Web.Authentication.IAuthenticationTelemetry,TestOnlyTelemetry>();
            // Identity-only host: no organization membership exists without SQL.
            services.RemoveAll<Wusool.Application.Catalog.IOrganizationAccess>();
            services.AddScoped<Wusool.Application.Catalog.IOrganizationAccess, NoMembershipOrganizationAccess>();
            services.RemoveAll<WusoolDbContext>();
            // Identity-only tests must never touch SQL. Keep a fail-closed descriptor
            // for DI validation; Profile tests replace it with their isolated relational store.
            services.AddScoped<WusoolDbContext>(_ => throw new InvalidOperationException(
                "This identity-only test host forbids database persistence. Use the isolated Profile fixture."));
            services.RemoveAll<IUserStore<IdentityUser>>();
            services.RemoveAll<IRoleStore<IdentityRole>>();
            services.AddSingleton<EphemeralIdentityStore>();
            services.AddScoped<IUserStore<IdentityUser>>(p => p.GetRequiredService<EphemeralIdentityStore>());
            services.AddScoped<IRoleStore<IdentityRole>>(p => p.GetRequiredService<EphemeralIdentityStore>());
            services.AddControllersWithViews().AddApplicationPart(typeof(FoundationProbeController).Assembly);
        });
    }

    public HttpClient CreateHttpsClient(bool cookies = true) => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = cookies
    });

    public async Task<TestAccount> ProvisionAsync(params string[] roles)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var manager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        // Established accounts: email already confirmed, so login never needs the registration table.
        var user = new IdentityUser { UserName = $"test-{Guid.NewGuid():N}@example.invalid", LockoutEnabled = true, EmailConfirmed = true };
        user.Email = user.UserName;
        var password = "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        Require(await users.CreateAsync(user, password));
        foreach (var role in roles)
        {
            if (!await manager.RoleExistsAsync(role)) Require(await manager.CreateAsync(new IdentityRole(role)));
            Require(await users.AddToRoleAsync(user, role));
        }
        return new(user.Id, user.Email, password);
    }

    public async Task ChangeAsync(string id, Func<UserManager<IdentityUser>, IdentityUser, Task> change)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        await change(users, (await users.FindByIdAsync(id))!);
    }

    public static async Task RefreshCsrfAsync(HttpClient client)
    {
        var token = await client.GetFromJsonAsync<Token>("/api/auth/antiforgery");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token!.RequestToken);
    }

    // Authenticator keys of fully provisioned test admins (ProfileSqliteFixture.AdminAccount), by email.
    public static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> AdminAuthenticatorKeys = new(StringComparer.OrdinalIgnoreCase);

    public static async Task<HttpResponseMessage> LoginAsync(HttpClient client, TestAccount account, string role = "User")
    {
        await RefreshCsrfAsync(client);
        if (role == "Admin" && AdminAuthenticatorKeys.TryGetValue(account.Email, out var key))
        {
            // Production admins sign in with a second factor and confirm a fresh step-up.
            var login = await client.PostAsJsonAsync("/api/auth/login", new { email = account.Email, password = account.Password, role, authenticatorCode = Totp(key) });
            if (!login.IsSuccessStatusCode) return login;
            await RefreshCsrfAsync(client);
            var stepUp = await client.PostAsJsonAsync("/api/auth/admin-step-up", new { currentPassword = account.Password, authenticatorCode = Totp(key) });
            // Leave no valid CSRF header behind, matching the password-only helper's post-login state.
            client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            return stepUp.IsSuccessStatusCode ? login : stepUp;
        }
        return await client.PostAsJsonAsync("/api/auth/login", new { email = account.Email, password = account.Password, role });
    }

    public static string Totp(string key)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567"; var bytes = new List<byte>(); int bits = 0, value = 0;
        foreach (var c in key.ToUpperInvariant()) { var i = alphabet.IndexOf(c); if (i < 0) continue; value = (value << 5) | i; bits += 5; if (bits >= 8) { bits -= 8; bytes.Add((byte)(value >> bits)); } }
        var counter = new byte[8]; System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counter, DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30);
        var h = System.Security.Cryptography.HMACSHA1.HashData(bytes.ToArray(), counter); var offset = h[^1] & 15;
        var n = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(h.AsSpan(offset, 4)) & 0x7fffffff; return (n % 1000000).ToString("D6");
    }

    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join(",", result.Errors.Select(e => e.Code)));
    }
    private sealed record Token(string RequestToken);
    public sealed record TestAccount(string Id, string Email, string Password);
    private sealed class NoMembershipOrganizationAccess : Wusool.Application.Catalog.IOrganizationAccess
    {
        public Task<Wusool.Application.Catalog.MembershipContext?> ContextAsync(string owner, CancellationToken ct) => Task.FromResult<Wusool.Application.Catalog.MembershipContext?>(null);
        public Task<bool> AllowsAsync(string owner, Guid organization, Guid branch, string permission, CancellationToken ct) => Task.FromResult(false);
    }
    public sealed class TestClock : TimeProvider
    {
        private long offsetTicks;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow.AddTicks(Interlocked.Read(ref offsetTicks));
        public void Advance(TimeSpan amount) => Interlocked.Add(ref offsetTicks, amount.Ticks);
    }
}

// Explicit identity-only fixture double. Production always uses SqlAccountSessionRegistry.
public sealed class TestOnlySessionRegistry:Wusool.Web.Authentication.IAccountSessionRegistry
{
 public Task<bool> AccountAvailableAsync(string userId,CancellationToken ct)=>Task.FromResult(true); // Identity-only fixture has no AccountSecurityStates store.
 private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid,Wusool.Domain.Schema.Security.AccountSession> rows=new();
 public Task CreateAsync(Wusool.Domain.Schema.Security.AccountSession session,CancellationToken ct){rows[session.Id]=session;return Task.CompletedTask;}
 public Task<bool> ValidAsync(Guid id,string userId,byte[] hash,DateTimeOffset now,CancellationToken ct)=>Task.FromResult(rows.TryGetValue(id,out var s)&&s.UserId==userId&&s.RevokedAt==null&&s.ExpiresAt>now&&System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(s.HandleHash,hash));
 public Task RevokeAsync(Guid id,string userId,CancellationToken ct){if(rows.TryGetValue(id,out var s)&&s.UserId==userId)s.RevokedAt=DateTimeOffset.UtcNow;return Task.CompletedTask;}
}

public sealed class TestOnlyMaintenance:Wusool.Web.Configuration.IPortalMaintenance{public Task<string?> Message(string scope,CancellationToken ct)=>Task.FromResult<string?>(null);}

public sealed class TestOnlyTelemetry:Wusool.Web.Authentication.IAuthenticationTelemetry{public Task Record(string name,string? userId,string correlation,CancellationToken ct)=>Task.CompletedTask;}
