using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wusool.Web.Controllers.Api;

namespace Wusool.Tests;

public sealed class FoundationWebFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        // Deliberately override any developer secret/environment connection string.
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Wusool"] = "",
                ["https_port"] = "443",
                ["AllowedHosts"] = "localhost;wusool.example"
            }));
        builder.ConfigureServices(services =>
        {
            // This document/security host deliberately has no database. Maintenance
            // behavior is tested separately using the isolated relational fixture.
            services.RemoveAll<Wusool.Web.Configuration.IPortalMaintenance>();
            services.AddSingleton<Wusool.Web.Configuration.IPortalMaintenance, TestOnlyMaintenance>();
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.AddControllersWithViews().AddApplicationPart(typeof(FoundationProbeController).Assembly);
        });
    }

    public HttpClient CreateHttpsClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true
    });
}

// Test-only controllers are never included in the production Web assembly.
public sealed class FoundationProbeController : ApiControllerBase
{
    [HttpGet("protected")]
    public IActionResult Protected() => Ok();

    [Authorize(Roles = "Admin")]
    [HttpGet("admin")]
    public IActionResult Admin() => Ok();

    [AllowAnonymous]
    [HttpGet("forbidden")]
    public IActionResult Forbidden() => Forbid();

    [AllowAnonymous]
    [HttpPost("command")]
    public IActionResult Command(ProbeInput input) => Ok(new { input.Name });

    [AllowAnonymous]
    [HttpGet("failure")]
    public IActionResult Failure() => throw new InvalidOperationException("PRIVATE_EXCEPTION_DETAIL");

    public sealed record ProbeInput([Required] string? Name);
}

[Route("foundation-page")]
public sealed class FoundationPageController : Controller
{
    [HttpGet]
    public IActionResult Index() => Content("Protected page");
}
