using System.Net;
using System.Text.Json;
using Wusool.Tests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

public sealed class AccountSettingsTests
{
    [Fact]
    public async Task AnonymousAndForgedFlags_CannotReadProtectedDocumentOrModules()
    {
        using var factory=new AuthenticationWebFactory();using var client=factory.CreateHttpsClient(false);
        foreach(var path in new[]{"/user/html/account-settings.html?returnTo=https%3A%2F%2Fevil.example&x=1","/migration/account-settings/app.js"})
        {
            using var request=new HttpRequestMessage(HttpMethod.Get,path);request.Headers.Add("Cookie","wusoolAdminLoggedIn=true; wusool.session.v2=forged");
            var response=await client.SendAsync(request);Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
            Assert.Equal("/visitor/html/login.html",response.Headers.Location!.AbsolutePath);Assert.Contains("returnTo=",response.Headers.Location.Query);
            if(path.StartsWith("/user/"))Assert.Contains("%2Fuser%2Fhtml%2Faccount-settings.html",response.Headers.Location.Query,StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task AuthenticatedAdmin_IsForbiddenOnUserPageAndScopedModules()
    {
        using var factory=new AuthenticationWebFactory();var account=await factory.ProvisionAsync("Admin");using var client=factory.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.OK,(await LoginAsync(client,account,"Admin")).StatusCode);
        foreach(var path in new[]{"/user/html/account-settings.html","/migration/account-settings/store.js"})
        {var response=await client.GetAsync(path);Assert.Equal(HttpStatusCode.Forbidden,response.StatusCode);Assert.Null(response.Headers.Location);}
    }

    [Fact]
    public async Task User_CanReadExactDocumentAndAllDependencies_ThenCsrfLogoutRevokesBrowserAccess()
    {
        using var factory=new AuthenticationWebFactory();var account=await factory.ProvisionAsync("User");using var client=factory.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.OK,(await LoginAsync(client,account)).StatusCode);
        var response=await client.GetAsync("/user/html/account-settings.html?x=1");Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.True(response.Headers.CacheControl?.NoStore);
        var root=factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var html=await response.Content.ReadAsStringAsync();Assert.Equal(Wusool.Web.Configuration.PortalUiHosting.Document(await File.ReadAllTextAsync(Path.Combine(root,"Views/User/AccountSettings.html")),"/user/html/account-settings.html").TrimEnd(),html.TrimEnd());
        Assert.Contains("script-src 'self'",response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.DoesNotContain("assets/wusool/app.js",html);Assert.DoesNotContain("assets/app-services.js",html);Assert.DoesNotContain("assets/storage-adapter.js",html);
        var paths=JsonSerializer.Deserialize<string[]>(await File.ReadAllTextAsync(Path.Combine(root,"Compatibility/AccountSettingsAssets.json")))!;
        foreach(var path in paths){var asset=await client.GetAsync('/'+path);Assert.Equal(HttpStatusCode.OK,asset.StatusCode);Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(root,"wwwroot",path)),await asset.Content.ReadAsByteArrayAsync());}
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsync("/api/auth/logout",null)).StatusCode);
        await RefreshCsrfAsync(client);Assert.Equal(HttpStatusCode.NoContent,(await client.PostAsync("/api/auth/logout",null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect,(await client.GetAsync("/user/html/account-settings.html")).StatusCode);
    }

    [Fact]
    public async Task NewlyHostedProtectedPages_AreExplicitlyFrontendOnly()
    {
        using var factory=new AuthenticationWebFactory();var account=await factory.ProvisionAsync("User");using var client=factory.CreateHttpsClient();await LoginAsync(client,account);
        foreach(var path in new[]{"/user/html/user-dashboard.html","/user/html/my-visits.html"})
        {var response=await client.GetAsync(path);Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Contains("/migration/frontend/boundary.js",await response.Content.ReadAsStringAsync());}
    }

    [Fact]
    public void RendererIsSourceDerived_AndBoundaryHasNoLocalAuthenticationOrBusinessFetch()
    {
        using var factory=new AuthenticationWebFactory();var root=factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var js=File.ReadAllText(Path.Combine(root,"wwwroot/migration/account-settings/app.js"));
        foreach(var forbidden in new[]{"refreshCatalog(","refreshBookings(","createBooking(","saveUser(","requiresInitialSetup"})Assert.DoesNotContain(forbidden,js);
        var boundary=File.ReadAllText(Path.Combine(root,"wwwroot/migration/account-settings/store.js"));
        foreach(var forbidden in new[]{"WusoolServices.login","WusoolServices.logout","sessionStorage","indexedDB","wusool.database.v2"})Assert.DoesNotContain(forbidden,boundary);
    }
}

