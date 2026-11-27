using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Wusool.Infrastructure.Persistence;

namespace Wusool.IntegrationTests;

public sealed class IntegrationCompletionSqlFactAttribute:FactAttribute
{
    public IntegrationCompletionSqlFactAttribute(){if(Environment.GetEnvironmentVariable("WUSOOL_COMPLETION_VERIFY")!="read-only")Skip="Explicit existing SQL Server read-only HTTP verification required.";}
}
public sealed class IntegrationCompletionHttpSqlTests
{
    [IntegrationCompletionSqlFact]
    public async Task RealSql_PublicPagesImagesAndCapacityBoundaries_NoPrincipalsOrProviderMocks()
    {
        var config=new ConfigurationBuilder().AddUserSecrets<Program>().Build();
        var cs=config.GetConnectionString("Wusool")!;var target=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(cs);
        Assert.Equal("Wusool_Dev",target.InitialCatalog);Assert.True(target.IntegratedSecurity);
        using var parent=new SqlAuthenticationWebFactory(cs,new EphemeralDataProtectionProvider());
        using var factory=parent.WithWebHostBuilder(b=>{
            b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{["DatabaseArchitecture:Use136Compatibility"]="true",["AccountIntegration:Enabled"]="true"}));
            b.ConfigureTestServices(s=>{s.RemoveAll<Consolidation136Settings>();s.AddSingleton(new Consolidation136Settings(true));foreach(var d in s.Where(d=>d.ServiceType==typeof(IHostedService)&&d.ImplementationType?.Namespace is "Wusool.Web.Tracking" or "Wusool.Web.Reporting" or "Wusool.Web.Automation").ToArray())s.Remove(d);});
        });
        factory.UseKestrel(o=>o.ListenLocalhost(7342,l=>l.UseHttps()));
        using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost:7342"),AllowAutoRedirect=false});
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
        Assert.True(db.Database.IsSqlServer());Assert.True(db.Uses136Compatibility);Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var before=new[]{await db.Users.CountAsync(),await db.AccountSessions.CountAsync(),await db.MediaAssets.CountAsync(),await db.PrivateStoredFiles.CountAsync()};
        foreach(var page in new[]{"home","accessibility-map","place-details","community-reviews","login","register","ai-accessibility-report","ai-assistant","booking-information","job-opportunities","smart-guidance","smart-match"})
        {
            var response=await client.GetAsync("/visitor/html/"+page+".html");Assert.Equal(HttpStatusCode.OK,response.StatusCode);
            Assert.Contains("ui-storage.js",await response.Content.ReadAsStringAsync());
        }
        var org=await db.Set<Wusool.Domain.Catalog.Organization>().AsNoTracking().OrderBy(o=>o.Id).Select(o=>o.Id).FirstAsync();
        foreach(var path in new[]{"/api/catalog-images/organization/"+org,"/api/catalog-capacity/organization/"+org,"/api/catalog-images/files/"+Guid.NewGuid(),"/api/catalog-image-resources/organizations/"+org+"/services"})
            Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
        foreach(var path in new[]{"/api/catalog-images/organization/"+org,"/api/catalog-images/"+Guid.NewGuid()+"/archive"})
            Assert.Equal(HttpStatusCode.Unauthorized,(await client.PostAsync(path,new StringContent("{}"))).StatusCode);
        var privateId=await db.MediaAssets.AsNoTracking().Where(m=>m.AvailabilityState!="catalog-image-public").Select(m=>m.Id).FirstAsync();
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/api/catalog-images/public/"+privateId)).StatusCode);
        var published=await client.GetAsync("/api/catalog-images/public/organization/"+org+"/list");Assert.Equal(HttpStatusCode.OK,published.StatusCode);
        Assert.True(JsonSerializer.Deserialize<JsonElement>(await published.Content.ReadAsStringAsync()).GetProperty("items").GetArrayLength()<=20);
        var env=factory.Services.GetRequiredService<IWebHostEnvironment>();var root=Path.GetFullPath(Path.Combine(env.ContentRootPath,"../.."));
        var start=new ProcessStartInfo("node"){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("artifacts/integration-completion/browser.cjs");
        using var browser=Process.Start(start)!;var stdout=browser.StandardOutput.ReadToEndAsync();var stderr=browser.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));await browser.WaitForExitAsync(timeout.Token);Assert.True(browser.ExitCode==0,await stderr+await stdout);
        Assert.Equal(before,new[]{await db.Users.CountAsync(),await db.AccountSessions.CountAsync(),await db.MediaAssets.CountAsync(),await db.PrivateStoredFiles.CountAsync()});
        await File.WriteAllTextAsync(Path.Combine(root,"artifacts/integration-completion/http-verification.json"),JsonSerializer.Serialize(new{passed=true,publicPages=12,privateBoundariesDenied=6,privateImageNotPublic=true,sqlCountsUnchanged=true,realSqlServer=true,readinessPreserved=true,utc=DateTimeOffset.UtcNow}));
    }
}
