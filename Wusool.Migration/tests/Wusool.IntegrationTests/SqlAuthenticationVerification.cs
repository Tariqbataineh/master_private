using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wusool.Infrastructure.Persistence;
using Xunit.Abstractions;

namespace Wusool.IntegrationTests;

public sealed class SqlAuthenticationVerification(ITestOutputHelper output)
{
    private const string ApprovedConnection = "Server=.;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool.Dev";
    private const string Migration = "20261029153843_InitialIdentityFoundation";
    private static readonly Uri Origin = new("https://localhost");

    [SqlAuthenticationFact]
    public async Task ApprovedSqlIdentityRoundTrip_WithExactRecordCleanup()
    {
        var connection = new ConfigurationBuilder().AddUserSecrets<Program>(optional: false)
            .Build().GetConnectionString("Wusool");
        Check(connection == ApprovedConnection, "STOP: user secret differs from the approved local development connection.");
        var protection = new EphemeralDataProtectionProvider();
        var runId = Guid.NewGuid().ToString("N");
        var userId = "phase3c-user-" + runId;
        var roleId = "phase3c-role-" + runId;
        var email = "phase3c-" + runId + "@example.invalid";
        // Never persist, log, report or put the password in an assertion message.
        var secret = "Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var report = new RunReport { UserId = userId, RoleId = roleId, Email = email };
        var journal = Path.Combine(FindSolution(), "compatibility", "phase3c-results.json");

        // Prerequisites run before the cleanup scope and before any database write.
        using (var preflight = new SqlAuthenticationWebFactory(connection!, protection))
        using (var scope = preflight.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
            await GuardAsync(db);
            Check(db.Database.ProviderName == "Microsoft.EntityFrameworkCore.SqlServer", "STOP: provider differs.");
            Check(scope.ServiceProvider.GetRequiredService<IUserStore<IdentityUser>>().GetType().Assembly.GetName().Name ==
                "Microsoft.AspNetCore.Identity.EntityFrameworkCore", "STOP: user store is not the production EF Identity store.");
            Check(scope.ServiceProvider.GetRequiredService<IRoleStore<IdentityRole>>().GetType().Assembly.GetName().Name ==
                "Microsoft.AspNetCore.Identity.EntityFrameworkCore", "STOP: role store is not the production EF Identity store.");
            var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
            Check(migrations.SequenceEqual(new[] { Migration }), "STOP: migration history differs.");
            Check(!(await db.Database.GetPendingMigrationsAsync()).Any(), "STOP: pending migrations exist; none may be applied.");
            report.Before = await CountsAsync(db);
            Check(report.Before.Values.All(x => x == 0), "STOP: existing Identity data found; no records may be modified.");
        }
        Save(journal, report); // Non-secret identifiers survive a testhost failure.
        output.WriteLine("SQL target/migration/stores confirmed. Tracked IDs: " + userId + "; " + roleId);

        try
        {
            var browser = new CookieContainer();
            string anonymousToken;
            using (var first = new SqlAuthenticationWebFactory(connection!, protection))
            {
                using (var scope = first.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
                    await GuardAsync(db);
                    Check((await CountsAsync(db)).Values.All(x => x == 0), "STOP: Identity data changed before provisioning.");
                    await using var transaction = await db.Database.BeginTransactionAsync();
                    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
                    var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
                    Require(await roles.CreateAsync(new IdentityRole { Id = roleId, Name = "User" }));
                    Require(await users.CreateAsync(new IdentityUser
                    {
                        Id = userId, UserName = email, Email = email, LockoutEnabled = true
                    }, secret));
                    Require(await users.AddToRoleAsync((await users.FindByIdAsync(userId))!, "User"));
                    await transaction.CommitAsync();
                    report.Provisioned = await CountsAsync(db);
                    Check(report.Provisioned["AspNetUsers"] == 1 && report.Provisioned["AspNetRoles"] == 1 &&
                        report.Provisioned["AspNetUserRoles"] == 1 && report.Provisioned.Values.Sum() == 3,
                        "Unexpected records after temporary provisioning.");
                }
                Save(journal, report);
                using var client = first.Browser(browser);
                await ProblemAsync(await client.GetAsync("/api/auth/me"), HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
                await ProblemAsync(await client.PostAsync("/api/auth/logout", null), HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
                Pass(report, "Anonymous me/logout return JSON 401 without redirects");

                anonymousToken = await CsrfAsync(client);
                var antiforgery = browser.GetCookies(Origin)["__Host-Wusool.Antiforgery"];
                Check(antiforgery is { Secure: true, HttpOnly: true, Path: "/" }, "Antiforgery cookie protections missing.");
                client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
                await ProblemAsync(await LoginAsync(client, email, secret), HttpStatusCode.BadRequest, "VALIDATION_ERROR");
                client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", "invalid");
                await ProblemAsync(await LoginAsync(client, email, secret), HttpStatusCode.BadRequest, "VALIDATION_ERROR");
                Check(browser.GetCookies(Origin)["__Host-Wusool.Auth"] is null, "CSRF failure issued an auth cookie.");
                Pass(report, "Login rejects missing/invalid CSRF; secure antiforgery cookie");

                await CsrfAsync(client);
                await ProblemAsync(await LoginAsync(client, email, "Wrong1!" + Guid.NewGuid().ToString("N")), HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
                using (var scope = first.Services.CreateScope())
                {
                    var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
                    var persisted = await users.FindByIdAsync(userId);
                    Check(persisted?.AccessFailedCount == 1, "Invalid login was not persisted through Identity lockout tracking.");
                }
                Pass(report, "Invalid password rejected; SQL failed-access count persisted");

                await ProblemAsync(await LoginAsync(client, email, secret, "Admin"), HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
                Check(browser.GetCookies(Origin)["__Host-Wusool.Auth"] is null, "Submitted Admin selector issued a cookie.");
                Pass(report, "Submitted Admin role cannot elevate SQL User");

                var login = await LoginAsync(client, email, secret);
                await AccountAsync(login, userId, email);
                var authCookie = browser.GetCookies(Origin)["__Host-Wusool.Auth"];
                Check(authCookie is { Secure: true, HttpOnly: true, Path: "/" }, "Application cookie protections missing.");
                Check(authCookie.Expires == DateTime.MinValue, "Unexpected persistent browser cookie.");
                var cookieHeader = login.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("__Host-Wusool.Auth="));
                Check(cookieHeader.Contains("samesite=lax", StringComparison.OrdinalIgnoreCase), "Cookie SameSite changed.");
                var options = first.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);
                var ticket = options.TicketDataFormat.Unprotect(authCookie.Value);
                Check(ticket is not null && ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier) == userId &&
                    ticket.Principal.IsInRole("User") && !ticket.Principal.IsInRole("Admin"), "Cookie principal is not server-derived User.");
                Pass(report, "Valid SQL login; server-derived cookie ID/role and secure nonpersistent cookie");

                await AccountAsync(await client.GetAsync("/api/auth/me?role=Admin&organizationId=foreign"), userId, email);
                Pass(report, "Authenticated me ignores client-controlled role/organization query");
            }

            // First app/DI container/EF contexts are disposed. Only cookie jar and
            // protection keys survive in memory; the account must be read from SQL.
            using (var second = new SqlAuthenticationWebFactory(connection!, protection))
            {
                using var client = second.Browser(browser);
                await AccountAsync(await client.GetAsync("/api/auth/me"), userId, email);
                using (var scope = second.Services.CreateScope())
                {
                    var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
                    var persisted = await users.FindByIdAsync(userId);
                    Check(persisted?.PasswordHash is not null && persisted.PasswordHash != secret, "Password hash persistence failed.");
                    Check((await users.GetRolesAsync(persisted!)).SequenceEqual(new[] { "User" }), "Stored role changed.");
                }
                Pass(report, "Fresh host accepts prior cookie and reads SQL account/hash/User assignment");

                await ProblemAsync(await client.PostAsync("/api/auth/logout", null), HttpStatusCode.BadRequest, "VALIDATION_ERROR");
                client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", anonymousToken);
                await ProblemAsync(await client.PostAsync("/api/auth/logout", null), HttpStatusCode.BadRequest, "VALIDATION_ERROR");
                await AccountAsync(await client.GetAsync("/api/auth/me"), userId, email);
                Pass(report, "Logout rejects missing and pre-login identity CSRF tokens");

                await CsrfAsync(client);
                var logout = await client.PostAsync("/api/auth/logout", null);
                Check(logout.StatusCode == HttpStatusCode.NoContent, "Logout did not return 204.");
                Check(logout.Headers.GetValues("Set-Cookie").Any(x => x.StartsWith("__Host-Wusool.Auth=;") && x.Contains("expires=", StringComparison.OrdinalIgnoreCase)), "Cookie deletion header missing.");
                Check(browser.GetCookies(Origin)["__Host-Wusool.Auth"] is null, "Browser retained the application cookie.");
                await ProblemAsync(await client.GetAsync("/api/auth/me"), HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
                Pass(report, "Valid logout clears cookie; subsequent me is unauthorized");

                using var freshBrowser = second.Browser(new CookieContainer());
                await CsrfAsync(freshBrowser);
                await AccountAsync(await LoginAsync(freshBrowser, email, secret), userId, email);
                await CsrfAsync(freshBrowser);
                Check((await freshBrowser.PostAsync("/api/auth/logout", null)).StatusCode == HttpStatusCode.NoContent, "Fresh browser logout failed.");
                Pass(report, "Fresh browser on fresh host can log in from persisted SQL credentials");
            }
            report.TestsPassed = true;
        }
        finally
        {
            try
            {
                using var cleanup = new SqlAuthenticationWebFactory(connection!, protection);
                using var scope = cleanup.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
                await GuardAsync(db);
                await using var transaction = await db.Database.BeginTransactionAsync();
                var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId);
                var role = await db.Roles.SingleOrDefaultAsync(x => x.Id == roleId);
                Check(user is null || user.UserName == email && user.Email == email, "CLEANUP STOP: tracked user identity differs.");
                Check(role is null || role.Name == "User", "CLEANUP STOP: tracked role differs.");
                Check(!await db.UserRoles.AnyAsync(x => x.UserId == userId && x.RoleId != roleId || x.RoleId == roleId && x.UserId != userId), "CLEANUP STOP: unrelated role assignments reference temporary records.");
                Check(!await db.UserClaims.AnyAsync(x => x.UserId == userId) &&
                    !await db.UserTokens.AnyAsync(x => x.UserId == userId),
                    "CLEANUP STOP: untracked dependent records found.");
                // Exact IDs only. The one tracked user-role join is removed by
                // the existing FK cascade; never truncate or delete by role name.
                if (user is not null) Require(await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().DeleteAsync(user));
                if (role is not null) Require(await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().DeleteAsync(role));
                await transaction.CommitAsync();
                report.After = await CountsAsync(db);
                Check(!await db.Users.AnyAsync(x => x.Id == userId) && !await db.Roles.AnyAsync(x => x.Id == roleId), "CLEANUP FAILED: tracked records remain.");
                Check(report.Before.OrderBy(x => x.Key).SequenceEqual(report.After.OrderBy(x => x.Key)), "CLEANUP FAILED: counts differ from preflight.");
                report.CleanupSucceeded = true;
                output.WriteLine("Exact-ID cleanup succeeded; all seven Identity tables returned to baseline zero counts.");
            }
            catch
            {
                report.CleanupSucceeded = false;
                output.WriteLine("CLEANUP FAILED. Use the non-secret tracked IDs in compatibility/phase3c-results.json; do not run broad deletes.");
                throw;
            }
            finally { Save(journal, report); }
        }
    }

    private static async Task GuardAsync(WusoolDbContext db)
    {
        await db.Database.OpenConnectionAsync();
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')),CONVERT(nvarchar(128),SERVERPROPERTY('InstanceName')),DB_NAME(),CONVERT(nvarchar(40),CONNECTIONPROPERTY('auth_scheme'))";
        using var reader = await command.ExecuteReaderAsync();
        Check(await reader.ReadAsync() && reader.GetString(0) == "DESKTOP-D59CRII" && reader.IsDBNull(1) &&
            reader.GetString(2) == "Wusool_Dev" && reader.GetString(3) is "NTLM" or "KERBEROS", "STOP: actual SQL target/authentication differs.");
    }

    private static async Task<Dictionary<string, int>> CountsAsync(WusoolDbContext db) => new()
    {
        ["AspNetUsers"] = await db.Users.CountAsync(), ["AspNetRoles"] = await db.Roles.CountAsync(),
        ["AspNetUserRoles"] = await db.UserRoles.CountAsync(), ["AspNetUserClaims"] = await db.UserClaims.CountAsync(),
        
        ["AspNetUserTokens"] = await db.UserTokens.CountAsync()
    };

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string secret, string role = "User") =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password = secret, role });

    private static async Task<string> CsrfAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/antiforgery");
        Check(response.StatusCode == HttpStatusCode.OK && response.Headers.CacheControl?.NoStore == true, "Antiforgery endpoint failed.");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var token = json.RootElement.GetProperty("requestToken").GetString();
        Check(!string.IsNullOrEmpty(token), "Request token missing.");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token);
        return token!;
    }

    private static async Task AccountAsync(HttpResponseMessage response, string id, string email)
    {
        using (response)
        {
            Check(response.StatusCode == HttpStatusCode.OK && response.Headers.Location is null && response.Headers.CacheControl?.NoStore == true, "Account response failed.");
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var account = json.RootElement;
            Check(account.GetProperty("id").GetString() == id && account.GetProperty("email").GetString() == email &&
                account.GetProperty("role").GetString() == "User" && account.GetProperty("authenticationStatus").GetString() == "authenticated", "Account DTO is not server-derived.");
            Check(account.EnumerateObject().Select(x => x.Name).OrderBy(x => x).SequenceEqual(new[] { "authenticationStatus", "email", "id", "role" }), "Unexpected account DTO fields.");
        }
    }

    private static async Task ProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        using (response)
        {
            Check(response.StatusCode == status && response.Headers.Location is null && response.Content.Headers.ContentType?.MediaType == "application/problem+json", "Unexpected API error status/format.");
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Check(json.RootElement.GetProperty("code").GetString() == code, "Unexpected API error code.");
        }
    }

    private void Pass(RunReport report, string name) { report.Checks.Add(name); output.WriteLine("PASS: " + name); }
    private static void Check([DoesNotReturnIf(false)] bool condition, string message) => Assert.True(condition, message);
    private static void Require(IdentityResult result) => Check(result.Succeeded, "Identity operation failed; error codes: " + string.Join(",", result.Errors.Select(x => x.Code)));
    private static void Save(string path, RunReport report) => File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    private static string FindSolution()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Wusool.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Solution directory unavailable; no SQL writes allowed.");
    }

    private sealed class RunReport
    {
        public string Target { get; } = SqlAuthenticationFactAttribute.ApprovalTarget;
        public string MigrationId { get; } = Migration;
        public string UserId { get; init; } = "";
        public string RoleId { get; init; } = "";
        public string Email { get; init; } = "";
        public Dictionary<string, int> Before { get; set; } = new();
        public Dictionary<string, int> Provisioned { get; set; } = new();
        public Dictionary<string, int> After { get; set; } = new();
        public List<string> Checks { get; } = [];
        public bool TestsPassed { get; set; }
        public bool CleanupSucceeded { get; set; }
    }
}
