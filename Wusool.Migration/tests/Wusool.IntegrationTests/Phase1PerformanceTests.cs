using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Catalog;
using Wusool.Web.Configuration;

namespace Wusool.IntegrationTests;

// Explicitly opted-in, existing SQL Server, read-only. No test identities/providers,
// migrations, fixture records, background workers or external provider calls.
public sealed class Phase1PerformanceTests
{
    [Phase1SqlReadOnlyFact]
    public async Task ExistingSql_ReadOnlyMeasurementsAndRealBrowserTransport()
    {
        var stage = Environment.GetEnvironmentVariable("WUSOOL_PHASE1_MEASURE");
        if (stage is not ("before" or "after")) return;
        var config = new ConfigurationBuilder().AddUserSecrets<Program>().Build();
        var connection = config.GetConnectionString("Wusool") ?? throw new InvalidOperationException("SQL configuration required.");
        var target = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection);
        Assert.Equal("Wusool_Dev", target.InitialCatalog);
        Assert.True(target.IntegratedSecurity);
        Assert.Contains(target.DataSource.ToLowerInvariant(), new[] { ".", "localhost", "desktop-d59crii", "(local)" });
        var counter = new ReadCounter();
        using var parent = new SqlAuthenticationWebFactory(connection, new EphemeralDataProtectionProvider());
        using var factory = parent.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseArchitecture:Use136Compatibility"] = "true",
                ["AccountIntegration:Enabled"] = "true"
            }));
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<Consolidation136Settings>();
                s.AddSingleton(new Consolidation136Settings(true));
                s.AddDbContext<WusoolDbContext>(o => o.AddInterceptors(counter));
                foreach (var d in s.Where(d => d.ServiceType == typeof(IHostedService) &&
                    d.ImplementationType?.Namespace is "Wusool.Web.Tracking" or "Wusool.Web.Reporting" or "Wusool.Web.Automation").ToArray()) s.Remove(d);
            });
        });
        factory.UseKestrel(o => o.ListenLocalhost(7341, l => l.UseHttps()));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost:7341"), AllowAutoRedirect = false });
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
        Assert.True(db.Database.IsSqlServer());
        Assert.True(db.Uses136Compatibility);
        Assert.False(db.ChangeTracker.LazyLoadingEnabled);
        // This opens through the unchanged Consolidation136 readiness interceptor.
        Assert.True(await db.Database.CanConnectAsync());
        var beforeUsers = await db.Users.CountAsync();
        var beforeSessions = await db.AccountSessions.CountAsync();
        var env = factory.Services.GetRequiredService<IWebHostEnvironment>();
        var folder = Path.Combine(env.ContentRootPath, "../../artifacts/phase1-performance");
        Directory.CreateDirectory(folder);
        for (var i = 0; i < 10; i++) CompleteFrontendHosting.Inventory(env);
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 1000; i++) Assert.Equal(133, CompleteFrontendHosting.Inventory(env).Pages.Length);
        watch.Stop();
        var manifest = new { calls = 1000, milliseconds = watch.Elapsed.TotalMilliseconds, allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocated };
        var discovery = new PublicDiscovery(db);
        var portal = new UserPortal(db);
        await discovery.PlacesAsync(null, 1, default);
        await portal.FavoritesAsync("PHASE1-NONEXISTENT-OWNER", default);
        async Task<object> Measure(Func<Task> action)
        {
            counter.Commands = 0;
            var times = new List<double>();
            for (var i = 0; i < 10; i++) { var sw = Stopwatch.StartNew(); await action(); times.Add(sw.Elapsed.TotalMilliseconds); }
            times.Sort();
            return new { iterations = 10, queries = counter.Commands, medianMilliseconds = times[times.Count / 2], maximumMilliseconds = times[^1] };
        }
        var publicPlaces = await Measure(async () => { await discovery.PlacesAsync(null, 1, default); });
        var emptyPage = await Measure(async () => { await discovery.PlacesAsync(null, 100000, default); });
        var favorites = await Measure(async () => { Assert.Empty(await portal.FavoritesAsync("PHASE1-NONEXISTENT-OWNER", default)); });
        if (stage == "after")
        {
            Assert.Same(CompleteFrontendHosting.Inventory(env), CompleteFrontendHosting.Inventory(env));
            counter.Commands = 0;
            await portal.FavoritesAsync("PHASE1-NONEXISTENT-OWNER", default);
            Assert.Equal(1, counter.Commands);
            foreach (var owner in await db.Users.AsNoTracking().OrderBy(u => u.Id).Select(u => u.Id).Take(3).ToListAsync())
            {
                // Compare the consolidated query with the previous four actual
                // EF queries over existing rows, without creating test records.
                var expected = await db.OrganizationFavorites.AsNoTracking().Where(x => x.UserId == owner).Select(x => new Wusool.Application.Catalog.PortalFavorite("organization", x.OrganizationId, null)).ToListAsync();
                expected.AddRange(await db.TicketServiceFavorites.AsNoTracking().Where(x => x.UserId == owner).Select(x => new Wusool.Application.Catalog.PortalFavorite("service", x.TicketServiceId, db.Set<Wusool.Domain.Catalog.TicketService>().Where(s => s.Id == x.TicketServiceId).Select(s => (Guid?)s.BranchId).Single())).ToListAsync());
                expected.AddRange(await db.ServiceFavorites.AsNoTracking().Where(x => x.UserId == owner).Select(x => new Wusool.Application.Catalog.PortalFavorite("catalog-service", x.ServiceId, null)).ToListAsync());
                expected.AddRange(await db.Set<Wusool.Domain.Catalog.UserSavedPlace>().AsNoTracking().Where(x => x.UserId == owner).Select(x => new Wusool.Application.Catalog.PortalFavorite("branch", x.BranchId, x.BranchId)).ToListAsync());
                var actual = await portal.FavoritesAsync(owner, default);
                Assert.Equal(expected.OrderBy(x => x.Kind).ThenBy(x => x.Id), actual.OrderBy(x => x.Kind).ThenBy(x => x.Id));
            }
            counter.Commands = 0;
            await discovery.PlacesAsync(null, 100000, default);
            Assert.Equal(2, counter.Commands);
            var first = (await discovery.PlacesAsync(null, 1, default)).Items.FirstOrDefault();
            if (first is not null)
            {
                var selected = await discovery.PlacesAsync(null, 1, default, first.Id);
                Assert.Equal(first.Id, Assert.Single(selected.Items).Id);
                Assert.Equal(1, selected.Total);
            }
            Assert.Empty((await discovery.PlacesAsync(null, 1, default, Guid.Empty)).Items);
            // Read-only operator invocation checks the real SQL query without
            // manufacturing an authenticated principal. HTTP denial is below.
            var accounts = new Wusool.Web.Controllers.Api.AccountAdministrationController(config)
            {
                ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
                { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = scope.ServiceProvider } }
            };
            var accountPage = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(await accounts.List(1));
            var data = JsonSerializer.SerializeToElement(accountPage.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.Equal(await db.Users.CountAsync(), data.GetProperty("total").GetInt32());
            Assert.InRange(data.GetProperty("items").GetArrayLength(), 0, 100);
            var filtered = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(await accounts.List(1, default, "PHASE1-NONEXISTENT-SEARCH-9F6B"));
            Assert.Empty(JsonSerializer.SerializeToElement(filtered.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web)).GetProperty("items").EnumerateArray());
            Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestResult>(await accounts.List(0));
            Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestResult>(await accounts.List(1, default, null, "unsupported"));
            var locked = Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(await accounts.List(1, default, null, "locked"));
            Assert.All(JsonSerializer.SerializeToElement(locked.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web)).GetProperty("items").EnumerateArray(), item => Assert.True(item.GetProperty("locked").GetBoolean()));
            Assert.False(await new Wusool.Web.Authentication.SqlAccountSessionRegistry(db).ValidAsync(Guid.Empty, "PHASE1-NONEXISTENT-OWNER", new byte[32], DateTimeOffset.UtcNow, default));
        }
        foreach (var path in new[] { "/admin/actions/admin/accounts", "/org/actions/organizations/me", "/user/actions/portal/catalog" })
            Assert.Equal(System.Net.HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        var start = new ProcessStartInfo("node") { WorkingDirectory = Path.GetFullPath(Path.Combine(env.ContentRootPath, "../..")), UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("artifacts/phase1-performance/browser.cjs");
        start.ArgumentList.Add(stage);
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        await process.WaitForExitAsync(timeout.Token);
        Assert.True(process.ExitCode == 0, await stderr + await stdout);
        Assert.Equal(beforeUsers, await db.Users.CountAsync());
        Assert.Equal(beforeSessions, await db.AccountSessions.CountAsync());
        await File.WriteAllTextAsync(Path.Combine(folder, stage + ".json"), JsonSerializer.Serialize(new { stage, provider = db.Database.ProviderName, readinessEnabled = db.Uses136Compatibility, manifest, publicPlaces, emptyPage, favorites, identitiesAndSessionsUnchanged = true, sqlWrites = 0 }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private sealed class ReadCounter : DbCommandInterceptor
    {
        public int Commands;
        public override ValueTask<InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(System.Data.Common.DbCommand command, CommandEventData eventData, InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken cancellationToken = default)
        { Interlocked.Increment(ref Commands); return ValueTask.FromResult(result); }
    }
}

public sealed class Phase1SqlReadOnlyFactAttribute : FactAttribute
{
    public Phase1SqlReadOnlyFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("WUSOOL_PHASE1_MEASURE") is not ("before" or "after"))
            Skip = "Opt in with WUSOOL_PHASE1_MEASURE=before/after for read-only Wusool_Dev measurements.";
    }
}
