using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;

namespace Wusool.IntegrationTests;

// No store, DbContext, UserManager, SignInManager, authorization or cookie override.
// Configuration is pinned to the checked development secret. Shared ephemeral
// protection keys allow a cookie to cross two fresh hosts without writing keys.
internal sealed class SqlAuthenticationWebFactory(string connection, IDataProtectionProvider protection)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Wusool"] = connection,
                ["https_port"] = "443", ["AllowedHosts"] = "localhost"
            }));
        // Do not log request payloads, SQL parameters, credentials or cookie values.
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services => services.AddSingleton(protection));
    }

    public HttpClient Browser(CookieContainer cookies)
    {
        var client = CreateDefaultClient(new CookieContainerHandler(cookies));
        client.BaseAddress = new Uri("https://localhost");
        return client;
    }
}

public sealed class SqlAuthenticationFactAttribute : Xunit.FactAttribute
{
    public const string ApprovalVariable = "WUSOOL_PHASE3C_SQL_AUTH_APPROVAL";
    public const string ApprovalTarget = "DESKTOP-D59CRII/Wusool_Dev";
    public SqlAuthenticationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(ApprovalVariable) != ApprovalTarget)
            Skip = "Requires explicit Phase 3C SQL write approval for DESKTOP-D59CRII/Wusool_Dev; never enabled by normal tests.";
    }
}
