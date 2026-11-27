using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wusool.Application.Profiles;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;

// Admin "Add User": the admin never sets a password and the account has no role until the
// person confirms the email, chooses a private password and accepts the terms.
public sealed class AdminUserInvitationTests
{
    private sealed class Mail : IRegistrationEmail, IAccountEmail
    {
        public bool IsConfigured => true;
        public string? ConfirmId, ConfirmToken, SetupId, SetupToken;
        public Task SendConfirmationAsync(string email, string id, string token, CancellationToken ct) { ConfirmId = id; ConfirmToken = token; return Task.CompletedTask; }
        public Task SendResetAsync(string email, string id, string token, CancellationToken ct) => Task.CompletedTask;
        public Task SendAccountSetupAsync(string email, string id, string token, CancellationToken ct) { SetupId = id; SetupToken = token; return Task.CompletedTask; }
    }
    private static string Secret() => "Aa1_" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
    private static ProfileSqliteFixture Fixture(Mail mail) => new(customize: s => { s.RemoveAll<IAccountEmail>(); s.RemoveAll<IRegistrationEmail>(); s.AddSingleton<IAccountEmail>(mail); s.AddSingleton<IRegistrationEmail>(mail); }, registration: true, accounts: true);

    [Fact]
    public async Task AddUser_InvitesThenActivatesOnlyAfterEmailPasswordAndTerms()
    {
        var mail = new Mail(); using var f = Fixture(mail);
        await f.Account(); // ensures the User role exists
        var admin = await f.Account("Admin"); var key = await P0SecurityIntegrationTests.EnableMfa(f, admin);
        await P0SecurityIntegrationTests.Grant(f, "security.accounts.read", "security.accounts.manage");
        using var a = f.Client(); await P0SecurityIntegrationTests.LoginMfa(a, admin, key); await P0SecurityIntegrationTests.StepUp(a, admin, key);
        var address = "invited-" + Guid.NewGuid().ToString("N") + "@example.org";
        var input = new { name = "Invited Visitor", email = address, phone = "0790000000", city = "Amman", reason = "Requested by support ticket" };

        // Validation is enforced on the server.
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync("/api/admin/accounts", input with { phone = "123" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync("/api/admin/accounts", new { input.name, input.email, input.phone, input.city, reason = "", role = "Admin" })).StatusCode);

        var created = await a.PostAsJsonAsync("/api/admin/accounts", input);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(mail.ConfirmToken);
        Assert.Equal(HttpStatusCode.Conflict, (await a.PostAsJsonAsync("/api/admin/accounts", input)).StatusCode);

        using (var scope = f.Factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = (await users.FindByEmailAsync(address))!;
            Assert.False(user.EmailConfirmed); Assert.False(await users.HasPasswordAsync(user)); Assert.Empty(await users.GetRolesAsync(user));
            var db = scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
            Assert.True(await db.Set<Wusool.Domain.Communication.AuditEvent>().AnyAsync(e => e.Action == "invite-user-account" && e.ResourceId == user.Id));
        }

        // Admin list shows the honest pending state.
        var list = await a.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/admin/accounts?search=" + Uri.EscapeDataString(address));
        Assert.Equal("confirmation-smtp-accepted", list.GetProperty("items")[0].GetProperty("invitation").GetString());

        // The person confirms the email, receives a private password-setup link, and must accept the terms.
        using var c = f.Client(); await RefreshCsrfAsync(c);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsJsonAsync("/api/auth/confirm-email", new { userId = mail.ConfirmId, token = mail.ConfirmToken })).StatusCode);
        Assert.Equal(mail.ConfirmId, mail.SetupId); Assert.NotNull(mail.SetupToken);
        var password = Secret();
        var reset = new { userId = mail.SetupId, token = mail.SetupToken, newPassword = password, confirmPassword = password, terms = false };
        Assert.NotEqual(HttpStatusCode.NoContent, (await c.PostAsJsonAsync("/api/auth/reset-password", reset)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsJsonAsync("/api/auth/reset-password", reset with { terms = true })).StatusCode);

        using var u = f.Client();
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(u, new TestAccount(mail.SetupId!, address, password))).StatusCode);
        using (var scope = f.Factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = (await users.FindByEmailAsync(address))!;
            Assert.Equal(["User"], await users.GetRolesAsync(user));
        }
    }

    [Fact]
    public async Task AddUser_RequiresAdminWithAccountPermission()
    {
        var mail = new Mail(); using var f = Fixture(mail);
        var visitor = await f.Account();
        using var c = f.Client(); await LoginAsync(c, visitor); await RefreshCsrfAsync(c);
        var response = await c.PostAsJsonAsync("/api/admin/accounts", new { name = "Someone", email = "x-" + Guid.NewGuid().ToString("N") + "@example.org", phone = "0790000000", city = "Amman", reason = "nope" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(mail.ConfirmToken);
    }
}
