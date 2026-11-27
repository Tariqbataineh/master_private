using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wusool.Application.Catalog;
using Wusool.Tests;
using Wusool.Web.Configuration;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

public sealed class CompleteFrontendHostingTests
{
    [Fact]
    public async Task IsolatedBrowser_NewPagesRenderWithoutLocalBusinessPersistence()
        =>await RunBrowser("compatibility/frontend-complete/browser.cjs",8);
    [Fact]
    public async Task FinalVerification_All133Pages_DesktopMobileEnglishArabic()
        =>await RunBrowser("compatibility/frontend-verification/browser.cjs",30);
    private static async Task RunBrowser(string script,int minutes)
    {
        // Existing relational fixture permits genuine empty/missing-profile reads;
        // it is guarded SQLite memory, never Wusool_Dev or a business-data fallback.
        var relational=script.Contains("frontend-verification/",StringComparison.Ordinal);
        using var fixture=relational?new ProfileSqliteFixture(customize:s=>{s.RemoveAll<IOrganizationAccess>();s.AddScoped<IOrganizationAccess,TestMembership>();s.RemoveAll<IOrganizationOnboarding>();s.AddScoped<IOrganizationOnboarding,EmptyOnboarding>();},hostingPort:7189):null;
        using var factory=new AuthenticationWebFactory();using var host=fixture?.Factory??factory.WithWebHostBuilder(b=>{b.UseSetting("https_port","7189");b.ConfigureServices(s=>{s.RemoveAll<IOrganizationAccess>();s.AddScoped<IOrganizationAccess,TestMembership>();s.RemoveAll<IOrganizationOnboarding>();s.AddScoped<IOrganizationOnboarding,EmptyOnboarding>();});});
        if(!relational)host.UseKestrel(o=>o.ListenLocalhost(7189,l=>l.UseHttps()));using var client=host.CreateClient();var accounts=new Dictionary<string,object>();
        foreach(var role in new[]{"User","Admin","Organization"}){using var scope=host.Services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Microsoft.AspNetCore.Identity.IdentityUser>>();var roles=scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.RoleManager<Microsoft.AspNetCore.Identity.IdentityRole>>();Assert.True((await roles.CreateAsync(new(role))).Succeeded);var email="browser-"+Guid.NewGuid().ToString("N")+"@example.invalid";var password="Aa1_"+Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));var user=new Microsoft.AspNetCore.Identity.IdentityUser{UserName=email,Email=email};Assert.True((await users.CreateAsync(user,password)).Succeeded);Assert.True((await users.AddToRoleAsync(user,role)).Succeeded);accounts.Add(role,new{email,password,role});}
        var env=host.Services.GetRequiredService<IWebHostEnvironment>();var root=Directory.GetParent(Directory.GetParent(env.ContentRootPath)!.FullName)!.FullName;var inventory=CompleteFrontendHosting.Inventory(env);
        var start=new System.Diagnostics.ProcessStartInfo("node"){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add(script);start.Environment["NODE_USE_SYSTEM_CA"]="1";
        using var process=System.Diagnostics.Process.Start(start)!;await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{accounts,pages=inventory.Pages.Select(p=>new{p.Route,p.Role,p.NewHosting}),@base="https://localhost:7189"},new JsonSerializerOptions(JsonSerializerDefaults.Web)));await process.StandardInput.FlushAsync();process.StandardInput.Close();var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(minutes));try{await process.WaitForExitAsync(timeout.Token);}finally{if(!process.HasExited)process.Kill(true);} _=await error;Assert.Equal(0,process.ExitCode);Assert.Contains("FRONTEND_BROWSER_PASS",await output);
    }
    // Test-only live membership context; no SQL or application provisioning code.
    private sealed class NoSubscriptions:Wusool.Application.Billing.ISubscriptions
    {
        public Task<Wusool.Application.Catalog.CatalogPage<Wusool.Application.Billing.SubscriptionData>> ListAsync(Wusool.Application.Catalog.ManagementActor actor,int page,int pageSize,CancellationToken ct)=>throw new NotSupportedException();
        public Task<Wusool.Application.Billing.SubscriptionData?> CurrentAsync(Guid organization,CancellationToken ct)=>Task.FromResult<Wusool.Application.Billing.SubscriptionData?>(null);
        public Task<Wusool.Application.Billing.SubscriptionData?> GrantAsync(Guid organization,CancellationToken ct)=>Task.FromResult<Wusool.Application.Billing.SubscriptionData?>(null);
        public Task<Wusool.Application.Billing.SubscriptionData> GrantAsync(string actor,Wusool.Application.Billing.EnterpriseGrant grant,bool create,Guid? expected,CancellationToken ct)=>throw new NotSupportedException();
        public Task<bool> AllowsAsync(Guid organization,string feature,CancellationToken ct)=>Task.FromResult(false);
    }
    private sealed class EmptyOnboarding:IOrganizationOnboarding { public Task<OrganizationOnboardingStatus?> StatusAsync(string owner,CancellationToken ct)=>Task.FromResult<OrganizationOnboardingStatus?>(null); }
    // Only Organization-role accounts represent the test organization; ordinary users have no membership.
    private sealed class TestMembership(Microsoft.AspNetCore.Identity.UserManager<Microsoft.AspNetCore.Identity.IdentityUser> users):IOrganizationAccess
    {
        public async Task<MembershipContext?> ContextAsync(string owner,CancellationToken ct){var user=await users.FindByIdAsync(owner);return user!=null&&await users.IsInRoleAsync(user,"Organization")?new(Guid.NewGuid(),Guid.Parse("11111111-1111-1111-1111-111111111111"),"active","approved","representative",true,[],new(true,true,true,true,true,true)):null;}
        public Task<bool> AllowsAsync(string owner,Guid organization,Guid branch,string permission,CancellationToken ct)=>Task.FromResult(false);
    }
    [Fact]
    public async Task All133Documents_Resolve_WithExactRoleBoundaries_AndNoDatabase()
    {
        using var factory=new AuthenticationWebFactory();using var host=factory.WithWebHostBuilder(b=>b.ConfigureServices(s=>{s.RemoveAll<IOrganizationAccess>();s.AddScoped<IOrganizationAccess,TestMembership>();s.RemoveAll<IOrganizationOnboarding>();s.AddScoped<IOrganizationOnboarding,EmptyOnboarding>();s.RemoveAll<Wusool.Application.Billing.ISubscriptions>();s.AddScoped<Wusool.Application.Billing.ISubscriptions,NoSubscriptions>();}));
        var env=host.Services.GetRequiredService<IWebHostEnvironment>();var inventory=CompleteFrontendHosting.Inventory(env);Assert.Equal(132,inventory.Pages.Length);Assert.Equal(109,inventory.Pages.Count(p=>p.NewHosting));
        using var anonymous=host.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
        async Task<TestAccount> Account(string role){using var scope=host.Services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Microsoft.AspNetCore.Identity.IdentityUser>>();var roles=scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.RoleManager<Microsoft.AspNetCore.Identity.IdentityRole>>();if(!await roles.RoleExistsAsync(role))Assert.True((await roles.CreateAsync(new(role))).Succeeded);var email="hosting-"+Guid.NewGuid().ToString("N")+"@example.invalid";var password="Aa1_"+Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));var user=new Microsoft.AspNetCore.Identity.IdentityUser{UserName=email,Email=email,EmailConfirmed=true};Assert.True((await users.CreateAsync(user,password)).Succeeded);Assert.True((await users.AddToRoleAsync(user,role)).Succeeded);return new(user.Id,email,password);}
        var clients=new Dictionary<string,HttpClient>();try{
            foreach(var role in new[]{"User","Admin","Organization"}){var account=await Account(role);var c=host.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});clients.Add(role,c);Assert.Equal(HttpStatusCode.OK,(await LoginAsync(c,account,role)).StatusCode);}
            foreach(var page in inventory.Pages){
                var unauth=await anonymous.GetAsync(page.Route+"?hostingCheck=1");Assert.Equal(page.Role is null?HttpStatusCode.OK:HttpStatusCode.Redirect,unauth.StatusCode);
                // Admin authorization is SQL-backed (permissions/MFA); compiled Admin pages are covered by AdminRazorMvcTests.
                if(page.Role=="Admin"){Assert.Equal(HttpStatusCode.Forbidden,(await clients["User"].GetAsync(page.Route)).StatusCode);continue;}
                var c=page.Role is null?anonymous:clients[page.Role];var response=await c.GetAsync(page.Route+"?hostingCheck=1");Assert.True(response.StatusCode==HttpStatusCode.OK,page.Route+" "+response.StatusCode);var html=await response.Content.ReadAsStringAsync();Assert.Contains("<html",html,StringComparison.OrdinalIgnoreCase);
                var original=await File.ReadAllTextAsync(Path.Combine(env.ContentRootPath,page.RazorView!));
                var title=System.Text.RegularExpressions.Regex.Match(original,"<title>[\\s\\S]*?</title>",System.Text.RegularExpressions.RegexOptions.IgnoreCase).Value;
                Assert.NotEmpty(title);Assert.Contains(title,html,StringComparison.Ordinal);
                if(page.NewHosting){if(page.Role=="User")Assert.Contains("name=\"wusool-renderer\" content=\"razor-mvc\"",html);else Assert.True(html.Contains("/migration/frontend/boundary.js",StringComparison.Ordinal)||page.Role is null&&html.Contains("/migration/public/visitor/boundary.js",StringComparison.Ordinal)&&html.Contains("name=\"wusool-renderer\" content=\"razor-mvc\"",StringComparison.Ordinal)||page.Role is "Admin" or "Organization"&&html.Contains("name=\"wusool-server-portal\" content=\""+page.Role+"\"",StringComparison.Ordinal),page.Route+" must retain its active server portal boundary.");Assert.DoesNotContain("src=\"../../assets/services/local.js\"",html);Assert.True(response.Headers.CacheControl?.NoStore);}
                if(page.Role is not null){var wrong=clients[page.Role=="User"?"Admin":"User"];Assert.Equal(HttpStatusCode.Forbidden,(await wrong.GetAsync(page.Route)).StatusCode);}
            }
            foreach(var asset in inventory.Assets){
                foreach(var role in asset.Roles){var c=role=="Anonymous"?anonymous:clients[role];var response=await c.GetAsync('/'+asset.Path);Assert.True(response.StatusCode==HttpStatusCode.OK,asset.Path+" as "+role+": "+response.StatusCode);if(asset.Path.EndsWith(".css",StringComparison.Ordinal))Assert.Equal("text/css",response.Content.Headers.ContentType?.MediaType);}
            }
            Assert.Equal(HttpStatusCode.NotFound,(await clients["User"].GetAsync("/FrontendDocuments/Index?view=admin/html/admin-users.html")).StatusCode);
        }finally{foreach(var c in clients.Values)c.Dispose();}
    }
}
