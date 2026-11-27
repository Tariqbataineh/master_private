using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wusool.Application.Profiles;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

public sealed class UserRegistrationTests
{
    // Delivery boundary only; actual production Identity, EF, controllers and tokens.
    // Confirmation credentials are held only in this test object's process memory.
    private sealed class TestEmail(bool configured):IRegistrationEmail
    {
        public bool IsConfigured=>configured;
        public string? UserId;public string? Token;public int Sends;
        public Task SendConfirmationAsync(string email,string id,string token,CancellationToken ct){UserId=id;Token=token;Sends++;return Task.CompletedTask;}
    }
    [Fact]
    public async Task MissingEmailConfiguration_FailsBeforeAnyRegistrationWrite()
    {
        using var f=new ProfileSqliteFixture(registration:true);using var c=f.Client();await RefreshCsrfAsync(c);
        var password="Aa1_"+Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var r=await c.PostAsJsonAsync("/api/auth/register",new{name="Registration verification",phone="0790000000",email="unavailable@example.invalid",password,confirmPassword=password,terms=true});
        Assert.Equal(HttpStatusCode.ServiceUnavailable,r.StatusCode);
        using var s=f.Factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(0,await db.Users.CountAsync());Assert.Equal(0,await db.Set<Wusool.Domain.Profiles.UserRegistration>().CountAsync());Assert.Equal(0,await db.UserProfiles.CountAsync());
    }
    [Fact]
    public async Task Registration_RequiresCsrf_EmailConfirmation_AndAssignsOnlyServerUserRole()
    {
        var email=new TestEmail(true);
        using var f=new ProfileSqliteFixture(customize:s=>{s.RemoveAll<IRegistrationEmail>();s.AddSingleton<IRegistrationEmail>(email);},registration:true);
        await f.Account(); // Explicit isolated Identity fixture creates the required User role.
        using var c=f.Client();var address="new-"+Guid.NewGuid().ToString("N")+"@example.invalid";var password="Aa1_"+Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var body=new{name="Registration test",phone="0790000000",email=address,password,confirmPassword=password,terms=true};
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/auth/register",body)).StatusCode);
        await RefreshCsrfAsync(c);Assert.Equal(HttpStatusCode.Accepted,(await c.PostAsJsonAsync("/api/auth/register",body)).StatusCode);Assert.True(email.UserId is not null&&email.Token is not null);
        var account=new TestAccount(email.UserId!,address,password);
        var pendingLogin=await LoginAsync(c,account);Assert.Equal(HttpStatusCode.Forbidden,pendingLogin.StatusCode);Assert.Contains("EMAIL_VERIFICATION_REQUIRED",await pendingLogin.Content.ReadAsStringAsync());
        var wrong=await c.PostAsJsonAsync("/api/auth/resend-confirmation",new{email=address,currentPassword="Incorrect1_"});Assert.Equal(HttpStatusCode.Accepted,wrong.StatusCode);Assert.DoesNotContain("accepted-by-smtp",await wrong.Content.ReadAsStringAsync());Assert.Equal(1,email.Sends);
        var resent=await c.PostAsJsonAsync("/api/auth/resend-confirmation",new{email=address,currentPassword=password});Assert.Equal(HttpStatusCode.Accepted,resent.StatusCode);Assert.Contains("accepted-by-smtp",await resent.Content.ReadAsStringAsync());Assert.Equal(2,email.Sends);
        Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/auth/confirm-email",new{userId=email.UserId,token="invalid"})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/auth/confirm-email",new{userId=email.UserId,token=email.Token,role="Admin"})).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,(await c.PostAsJsonAsync("/api/auth/confirm-email",new{userId=email.UserId,token=email.Token})).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/auth/me")).StatusCode); // Confirmation does not sign in.
        Assert.Equal(HttpStatusCode.OK,(await LoginAsync(c,account)).StatusCode);
        using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var user=await db.Users.SingleAsync(u=>u.Id==email.UserId);Assert.True(user.EmailConfirmed);
        var roleNames=await(from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==user.Id select r.Name).ToListAsync();Assert.Equal("User",Assert.Single(roleNames));
        Assert.Equal("Registration test",(await db.UserProfiles.SingleAsync(p=>p.UserId==user.Id)).Name);
        Assert.NotNull((await db.Set<Wusool.Domain.Profiles.UserRegistration>().SingleAsync(p=>p.UserId==user.Id)).ConfirmedAt);
    }
    [Fact]
    public async Task EnabledDocument_UsesOnlyPageScopedRegistration_WithoutLocalBusinessBootstrap()
    {
        using var f=new ProfileSqliteFixture(registration:true);using var c=f.Client();var response=await c.GetAsync("/visitor/html/register.html");Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var html=await response.Content.ReadAsStringAsync();Assert.Contains("/migration/registration/register.js",html);Assert.DoesNotContain("src=\"../js/register.js\"",html);Assert.DoesNotContain("assets/services/local.js",html);Assert.DoesNotContain("assets/storage-adapter.js",html);Assert.DoesNotContain("assets/app-services.js",html);Assert.DoesNotContain("assets/platform-runtime.js",html);
        foreach(var asset in new[]{"register.js","boundary.js","page-runtime.js"})Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/migration/registration/"+asset)).StatusCode);
    }
}
