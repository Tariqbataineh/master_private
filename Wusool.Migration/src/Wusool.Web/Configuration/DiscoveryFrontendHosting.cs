using System.Text.Json;
using Microsoft.AspNetCore.StaticFiles;

namespace Wusool.Web.Configuration;

[AttributeUsage(AttributeTargets.Method)]
public sealed class DiscoveryFrontendCspAttribute : Attribute
{
    public bool MapScript { get; set; }
    public bool MapFrame { get; set; }
}

public static class DiscoveryFrontendHosting
{
    public static string Policy(DiscoveryFrontendCspAttribute page)
    {
        const string baseline = "default-src 'self'; base-uri 'self'; object-src 'none'; " +
            "frame-ancestors 'none'; form-action 'self'; " +
            "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
            "font-src 'self' data: https://fonts.gstatic.com; ";
        // Exact Maps bootstrap/module paths; never permit arbitrary remote scripts/eval.
        var scripts = page.MapScript
            ? "script-src 'self' https://maps.googleapis.com/maps/ https://maps.googleapis.com/maps-api-v3/ https://maps.gstatic.com/maps-api-v3/; "
            : "script-src 'self'; ";
        var frames = page.MapFrame
            ? "frame-src https://www.google.com/maps https://www.google.com/maps/; "
            : "frame-src 'none'; ";
        // Raster and satellite sources correspond to original map controls and Google's
        // documented Maps domains; scoped to the map page, without wildcard hosts.
        var mapSources = "https://maps.googleapis.com https://maps.gstatic.com https://mapsresources-pa.googleapis.com " +
            "https://khm.google.com https://khm.googleapis.com https://khm0.google.com https://khm1.google.com " +
            "https://khms0.google.com https://khms1.google.com https://khms2.google.com https://khms3.google.com";
        var images = "img-src 'self' data: blob:" + (page.MapScript ? " " + mapSources : "") + "; ";
        var connections = "connect-src 'self'" + (page.MapScript
            ? " https://maps.googleapis.com https://maps.gstatic.com https://mapsresources-pa.googleapis.com" : "") + ";";
        return baseline + scripts + frames + images + connections;
    }

    public static void MapDiscoveryFrontendAssets(this WebApplication app)
    {
        var paths = JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(
            app.Environment.ContentRootPath, "Compatibility", "DiscoveryAssets.json")))!;
        var types = new FileExtensionContentTypeProvider();
        foreach (var path in paths)
        {
            if (!types.TryGetContentType(path, out var type))
                throw new InvalidOperationException("Unknown discovery asset type: " + path);
            var physical = Path.Combine(app.Environment.WebRootPath, path.Replace('/', Path.DirectorySeparatorChar));
            app.MapGet("/" + path, () => Results.File(physical, type)).AllowAnonymous();
        }
    }
}
