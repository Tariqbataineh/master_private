
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Wusool.Application;
using Wusool.Infrastructure;
using Wusool.Web.Configuration;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR(o =>
{
    o.MaximumReceiveMessageSize = 8192;
    o.EnableDetailedErrors = false;
});

builder.Services.AddScoped<Wusool.Web.Tracking.OutdoorTracking>();
builder.Services.AddScoped<Wusool.Web.Tracking.RoadRoutes>();
builder.Services.AddHostedService<Wusool.Web.Tracking.TrackingRetention>();

builder.Services.AddHttpClient("OutdoorRoadRoutes", c =>
{
    c.Timeout = TimeSpan.FromSeconds(10);
    c.DefaultRequestHeaders.UserAgent.ParseAdd(
        "Wusool/1.0 development-project");
})
.ConfigurePrimaryHttpMessageHandler(() =>
    new HttpClientHandler
    {
        AllowAutoRedirect = false
    });

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// JoPACC PIS: fail-closed by default. Only Development + the JoPACC developer sandbox host gets the
// sandbox adapter; production needs a provider-issued OAuth/JWS profile (not yet implemented).
if (Wusool.Infrastructure.Payments.JoPaccSandboxRequestSecurity.Applies(builder.Configuration, builder.Environment))
    builder.Services.AddSingleton<Wusool.Infrastructure.Payments.IPisRequestSecurity, Wusool.Infrastructure.Payments.JoPaccSandboxRequestSecurity>();
else
    builder.Services.AddSingleton<Wusool.Infrastructure.Payments.IPisRequestSecurity, Wusool.Infrastructure.Payments.UnconfiguredPisRequestSecurity>();
builder.Services.AddScoped<Wusool.Infrastructure.Payments.CliqSandboxBilling>();

// PIS Payment Gateway - Backend only
builder.Services.AddHttpClient<
    Wusool.Infrastructure.Payments.PisPaymentGatewayClient>(
    (serviceProvider, client) =>
    {
        var configuration = serviceProvider
            .GetRequiredService<IConfiguration>();

        var baseUrl = configuration["PisPaymentGateway:BaseUrl"];

        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException(
                "PIS gateway BaseUrl is missing.");
        }

        if (!Uri.TryCreate(
                baseUrl,
                UriKind.Absolute,
                out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException(
                "PIS gateway BaseUrl must be a valid HTTPS URL.");
        }

        client.BaseAddress = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
        client.Timeout = TimeSpan.FromSeconds(90);
    })
    .ConfigurePrimaryHttpMessageHandler(() =>
        new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        })
    .RemoveAllLoggers();

builder.Services.AddWebFoundation();

if (builder.Configuration["Localization:Provider"] == "Dinov2")
{
    builder.Services.AddSingleton<
        Wusool.Web.AI.Localization.IFastVisionEncoder,
        Wusool.Web.AI.Localization.Dinov2VisionEncoder>();
}
else
{
    builder.Services.AddScoped<
        Wusool.Web.AI.Localization.IFastVisionEncoder,
        Wusool.Web.AI.Localization.LocalVisionEncoder>();
}

builder.Services.AddScoped<Wusool.Web.AI.Localization.LocalizationProofs>();

builder.Services.AddHttpClient<
    Wusool.Web.AI.IWusoolVision,
    Wusool.Web.AI.PythonVision>(
    client => { client.Timeout = TimeSpan.FromMinutes(4); client.MaxResponseContentBufferSize = 131072; })
.ConfigurePrimaryHttpMessageHandler(() =>
    new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false
    });

// Local photo analysis (accessibility-detector) when PythonVision:Enabled and PythonVision:AutoStart are set.
builder.Services.AddHostedService<Wusool.Web.Configuration.PythonVisionAutoStart>();

// Wusool AI assistant: local Python service (tools/wusool-assistant) chooses tools; AssistantTools runs them.
builder.Services.AddScoped<Wusool.Web.AI.Assistant.AssistantTools>();
builder.Services.AddHttpClient<
    Wusool.Web.AI.Assistant.IAssistantBrain,
    Wusool.Web.AI.Assistant.PythonAssistantBrain>(
    client => { client.Timeout = TimeSpan.FromSeconds(100); client.MaxResponseContentBufferSize = 4_000_000; })
.ConfigurePrimaryHttpMessageHandler(() =>
    new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false
    });

builder.Services.AddHttpClient<
    Wusool.Web.AI.IWusoolGuide,
    Wusool.Web.AI.PythonIndoorGuide>(
    client => { client.Timeout = TimeSpan.FromSeconds(25); client.MaxResponseContentBufferSize = 131072; })
.ConfigurePrimaryHttpMessageHandler(() =>
    new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false
    });

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<Wusool.Web.AI.TicketGuideMemory>();

// Orange Irbid live camera guide: a typed client of the local Python service (loopback only).
builder.Services.AddHttpClient<
    Wusool.Web.AI.IOrangeGuide,
    Wusool.Web.AI.OrangeGuideClient>(
    client => { client.Timeout = TimeSpan.FromSeconds(20); client.MaxResponseContentBufferSize = 8 * 1024 * 1024; })
.ConfigurePrimaryHttpMessageHandler(() =>
    new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false
    });
builder.Services.AddScoped<Wusool.Web.AI.IWusoolBranchInsight, Wusool.Web.AI.PythonBranchInsight>();
// Starts the local Python guide together with Wusool in development.
builder.Services.AddHostedService<Wusool.Web.Configuration.OrangeGuideAutoStart>();
// Starts local OmniVoice TTS together with Wusool in every environment (disable with OmniVoice:AutoStart=false).
builder.Services.AddHostedService<Wusool.Web.Configuration.OmniVoiceAutoStart>();
builder.Services.AddHostedService<Wusool.Web.Configuration.AssistantAutoStart>();
builder.Services.AddHttpClient(Wusool.Web.Configuration.OmniVoiceProxyHosting.ClientName, (services, client) =>
{
    var endpoint = services.GetRequiredService<IConfiguration>()["OmniVoice:Endpoint"]
        ?? Wusool.Web.Configuration.OmniVoiceProxyHosting.DefaultEndpoint;
    if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttp || !uri.IsLoopback)
        throw new InvalidOperationException("OmniVoice endpoint must be a loopback HTTP URL.");
    client.BaseAddress = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(70);
    client.MaxResponseContentBufferSize = 12 * 1024 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });

builder.Services.AddHttpClient(Wusool.Web.Configuration.OrangeAcademyGuideHosting.RecognizerClient, client => client.Timeout = TimeSpan.FromSeconds(25))
    .ConfigurePrimaryHttpMessageHandler(() =>
        new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false
        });

builder.Services.AddScoped<Wusool.Web.AI.VideoFrames>();
builder.Services.AddScoped<Wusool.Web.AI.BranchReadiness>();
builder.Services.AddScoped<SafeIncidentRecorder>();


builder.Services.AddHostedService<Wusool.Web.Reporting.NotificationEmailWorker>();

builder.Services.AddScoped<IPortalMaintenance, SqlPortalMaintenance>();

builder.Services.AddVisitorLoginIntegration();
builder.Services.AddSingleton<UserRegistrationIntegration>();
builder.Services.AddSingleton<ManagementLoginIntegration>();
builder.Services.AddRegistrationRateLimiting();

builder.Services.AddScoped<Wusool.Web.AI.NavigationBookingGate>();

builder.Services.AddStaticAssetPerformance();
var app = builder.Build();

// Only the explicitly enabled Development Stripe Sandbox provisions branch-plan catalogs.
// Idempotent EF Core inserts; does not update or delete any existing plan/price.
if (Wusool.Infrastructure.Payments.StripeSandboxSettings.SandboxHostingAllowed(app.Configuration, app.Environment) && app.Configuration.GetValue<bool>("Stripe:Enabled"))
{
    await using var branchScope = app.Services.CreateAsyncScope();
    await Wusool.Infrastructure.Payments.DynamicBranchPlanSeeder.EnsureAsync(
        branchScope.ServiceProvider.GetRequiredService<Wusool.Infrastructure.Persistence.WusoolDbContext>(),
        CancellationToken.None);
}


app.UseMvcPageRoutes();
app.UseRouting();
app.UseStaticAssetCompression();

app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";

    context.Response.Headers["Referrer-Policy"] =
        "strict-origin-when-cross-origin";

    var policy =
        context.GetEndpoint()?.Metadata
            .GetMetadata<DiscoveryFrontendCspAttribute>() is { } discoveryPage
            ? DiscoveryFrontendHosting.Policy(discoveryPage)
            : context.GetEndpoint()?.Metadata
                .GetMetadata<AuthenticationFrontendCspAttribute>() is { } authPage
            ? AuthenticationFrontendHosting.Policy(authPage)
            : context.GetEndpoint()?.Metadata
                .GetMetadata<PublicHomeCspAttribute>() is not null
            ? PublicHomeHosting.ContentSecurityPolicy
            : "default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'";
    context.Response.Headers["Content-Security-Policy"] = policy;
    // The assistant plays its generated voice reply from a blob: URL; without this the browser refuses the audio.
    // Some pages set their own policy later, so the directive is added just before the headers are sent.
    context.Response.OnStarting(() =>
    {
        var current = context.Response.Headers["Content-Security-Policy"].ToString();
        if (current.Length > 0 && !current.Contains("media-src", StringComparison.Ordinal))
            context.Response.Headers["Content-Security-Policy"] = current.TrimEnd().TrimEnd(';') + "; media-src 'self' blob:";
        return Task.CompletedTask;
    });

    await next();
});

// Safe responses in all environments;
// exception details stay in server logs.
app.UseExceptionHandler("/error");
app.UseSafeIncidentCapture();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStatusCodePages(async statusContext =>
{
    var context = statusContext.HttpContext;

    if (context.Request.Path.StartsWithSegments("/api") ||
        context.Request.Path.StartsWithSegments("/org/actions") ||
        context.Request.Path.StartsWithSegments("/admin/actions"))
    {
        await ApiProblems.WriteAsync(
            context,
            context.Response.StatusCode);
    }
});

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseStaticAssetCaching(app.Environment);
app.UsePortalMaintenance();
app.UseOrganizationPortalBoundary();
app.UseAntiforgery();

app.MapHealthChecks(
    "/health",
    new HealthCheckOptions())
    .AllowAnonymous();

app.MapGet("/org/activate-account.js", () => Results.File(Path.Combine(app.Environment.WebRootPath, "org/activate-account.js"), "text/javascript")).AllowAnonymous();
app.MapControllers();
app.MapPublicHomeAssets();
app.MapAuthenticationFrontendAssets();
app.MapDiscoveryFrontendAssets();
app.MapVisitorLoginIntegration();
app.MapAccountSettingsAssets();
app.MapUserProfileAssets();
app.MapNotificationsAssets();
app.MapManagementFrontend();
app.MapOrganizationPortalAssets();
app.MapAdminPortalAssets();
app.MapPortalUiAssets();
app.MapOrangeAcademyGuide();
app.MapOmniVoiceProxy();

var managementLogin =
    app.Services.GetRequiredService<ManagementLoginIntegration>();

if (managementLogin.Enabled)
{
    foreach (var name in new[]
    {
        "boundary.js",
        "page-runtime.js",
        "login.js"
    })
    {
        var file = Path.Combine(
            app.Environment.WebRootPath,
            "migration/management-login",
            name);

        app.MapGet(
            "/migration/management-login/" + name,
            () => Results.File(file, "text/javascript"))
            .AllowAnonymous();
    }
}

var registration =
    app.Services.GetRequiredService<UserRegistrationIntegration>();

if (registration.Enabled ||
    AccountFrontend.Enabled(app.Environment, app.Configuration))
{
    foreach (var name in new[]
    {
        "boundary.js",
        "page-runtime.js",
        "register.js"
    })
    {
        var file = Path.Combine(
            app.Environment.WebRootPath,
            "migration/registration",
            name);

        app.MapGet(
            "/migration/registration/" + name,
            () => Results.File(file, "text/javascript"))
            .AllowAnonymous();
    }
}

// Organization dashboard (v2) assets: available to signed-in Organization accounts only.
foreach (var (route, file, type) in new[]
{
    ("/org/portal/org-portal.css", "org/portal/org-portal.css", "text/css"),
    ("/org/portal/org-portal.js", "org/portal/org-portal.js", "text/javascript"),
    ("/org/portal/admin-portal.css", "org/portal/admin-portal.css", "text/css"),
    ("/org/images/dashboard-hero.webp", "org/images/dashboard-hero.webp", "image/webp"),
    ("/org/images/branch-thumb.webp", "org/images/branch-thumb.webp", "image/webp"),
})
{
    // Presentation-only assets (no data); the sign-in and registration pages need them before login.
    var physical = Path.Combine(app.Environment.WebRootPath, file);
    app.MapGet(route, () => Results.File(physical, type)).AllowAnonymous();
}
foreach (var (route, file, type) in new[]
{
    ("/org/css/organization-dashboard-v2.css", "org/css/organization-dashboard-v2.css", "text/css"),
})
{
    var physical = Path.Combine(app.Environment.WebRootPath, file);
    app.MapGet(route, () => Results.File(physical, type))
        .RequireAuthorization(p => p.RequireAuthenticatedUser().RequireRole("Organization"));
}

// Browsers request /favicon.ico on every page; serve the site icon anonymously (never a login redirect).
var faviconPath = Path.Combine(app.Environment.WebRootPath, MvcPageRouting.BrandingDirectory, "wusool-favicon.ico");
app.MapGet(
    "/favicon.ico",
    (HttpContext http) =>
    {
        if (!File.Exists(faviconPath)) return Results.NotFound();
        http.Response.Headers.CacheControl = "public, max-age=604800";
        return Results.File(faviconPath, "image/x-icon");
    })
    .AllowAnonymous();

app.MapControllerRoute(
    "areas",
    "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    "default",
    "{controller=Home}/{action=Index}/{id?}");

app.MapCompleteFrontend();
app.MapAccounts();
app.MapGet("/account/security.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/accounts/security.js"),"text/javascript")).RequireAuthorization();

// No EnsureCreated, Migrate, seeds,
// or startup database probes.
Wusool.Web.Configuration.PublicRazorPages.MapAssets(app);

foreach (var visionFile in new[]
{
    "assistive.js",
    "yolo-worker.mjs",
    "manifest.json",
    "yolox_nano.onnx",
    "vendor/ort.webgpu.min.mjs",
    "vendor/ort-wasm-simd-threaded.jsep.mjs",
    "vendor/ort-wasm-simd-threaded.jsep.wasm",
    "vendor/ort-wasm-simd-threaded.asyncify.mjs",
    "vendor/ort-wasm-simd-threaded.asyncify.wasm"
})
{
    var file = visionFile;

    app.MapGet(
        "/migration/vision/" + file,
        (HttpContext c) =>
        {
            c.Response.Headers.ContentSecurityPolicy =
                "default-src 'none'; script-src 'self' 'wasm-unsafe-eval'; connect-src 'self'; worker-src 'self';";

            return Results.File(
                Path.Combine(
                    app.Environment.WebRootPath,
                    "migration/vision",
                    file),
                file.EndsWith(".wasm")
                    ? "application/wasm"
                    : file.EndsWith(".js") || file.EndsWith(".mjs")
                    ? "text/javascript"
                    : file.EndsWith(".json")
                    ? "application/json"
                    : "application/octet-stream");
        })
        .RequireAuthorization(
            p => p.RequireRole("User"));
}

foreach (var f in new[]
{
    "live.js",
    "signalr.min.js",
    "nearby.js"
})
{
    var file = f;

    app.MapGet(
        "/migration/outdoor/" + file,
        () => Results.File(
            Path.Combine(
                app.Environment.WebRootPath,
                "migration/outdoor",
                file),
            "text/javascript"))
        .AllowAnonymous();
}

app.MapHub<Wusool.Web.Tracking.TicketTrackingHub>(
    "/hubs/outdoor-tracking");

app.Run();
public partial class Program;

