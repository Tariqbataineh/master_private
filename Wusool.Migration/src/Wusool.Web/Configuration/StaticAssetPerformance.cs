using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;

namespace Wusool.Web.Configuration;

/// <summary>
/// Fast path for static front-end files (CSS, JS, images, fonts, translation JSON).
/// These files contain no user data, so:
///  - the signed-in cookie is not re-validated against the database for them (pages and every
///    API/action call still run the full live session, membership and security-stamp check);
///  - they are compressed (only static files, never API responses, to avoid BREACH-style leaks);
///  - browsers may reuse them for a short time and then revalidate cheaply with ETag/304.
/// Authorization still runs for protected assets before any cached response is produced.
/// </summary>
public static class StaticAssetPerformance
{
    static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".css", ".js", ".mjs", ".map", ".json", ".png", ".jpg", ".jpeg", ".webp", ".gif", ".svg", ".ico",
        ".woff", ".woff2", ".ttf", ".otf", ".wasm", ".onnx",
    };
    static readonly string[] DynamicPrefixes =
    {
        "/api/", "/org/actions/", "/admin/actions/", "/user/actions/", "/visitor/actions/", "/account/actions/",
    };
    const string CacheControl = "private, max-age=600, must-revalidate";

    public static bool IsStaticAsset(HttpRequest request)
    {
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)) return false;
        var path = request.Path.Value;
        if (string.IsNullOrEmpty(path)) return false;
        foreach (var prefix in DynamicPrefixes)
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        return Extensions.Contains(Path.GetExtension(path));
    }

    public static IServiceCollection AddStaticAssetPerformance(this IServiceCollection services)
    {
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true; // safe: the pipeline only compresses static files without secrets
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["image/svg+xml", "text/javascript", "application/wasm"]);
        });
        services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        return services;
    }

    /// <summary>Compression for static files only.</summary>
    public static IApplicationBuilder UseStaticAssetCompression(this IApplicationBuilder app) =>
        app.UseWhen(context => IsStaticAsset(context.Request), branch => branch.UseResponseCompression());

    /// <summary>Validators and short-lived caching for static files. Must run after UseAuthorization.</summary>
    public static IApplicationBuilder UseStaticAssetCaching(this IApplicationBuilder app, IWebHostEnvironment env) => app.Use(async (context, next) =>
    {
        if (!IsStaticAsset(context.Request)) { await next(); return; }
        var relative = Uri.UnescapeDataString(context.Request.Path.Value!.TrimStart('/'));
        var root = Path.GetFullPath(env.WebRootPath);
        var physical = Path.GetFullPath(Path.Combine(root, relative));
        if (!physical.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(physical))
        {
            await next();
            return;
        }
        var info = new FileInfo(physical);
        var etag = $"\"{info.Length:x}-{info.LastWriteTimeUtc.Ticks:x}\"";
        if (context.Request.Headers.IfNoneMatch.ToString() == etag)
        {
            context.Response.StatusCode = StatusCodes.Status304NotModified;
            context.Response.Headers.ETag = etag;
            context.Response.Headers.CacheControl = CacheControl;
            return;
        }
        context.Response.OnStarting(() =>
        {
            if (context.Response.StatusCode == StatusCodes.Status200OK)
            {
                context.Response.Headers.ETag = etag;
                context.Response.Headers.LastModified = info.LastWriteTimeUtc.ToString("R");
                context.Response.Headers.CacheControl = CacheControl;
            }
            return Task.CompletedTask;
        });
        await next();
    });
}
