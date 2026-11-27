using System.Text.Json;
using Microsoft.AspNetCore.StaticFiles;

namespace Wusool.Web.Configuration;

[AttributeUsage(AttributeTargets.Method)]
public sealed class PublicHomeCspAttribute : Attribute;

public static class PublicHomeHosting
{
    // Only the migrated document receives these capabilities. Other pages/APIs keep
    // the foundation policy. Inline styles are required by original markup/Leaflet/GSAP.
    // No inline-script or eval permission is granted.
    public const string ContentSecurityPolicy =
        "default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; " +
        "form-action 'self'; script-src 'self'; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "font-src 'self' data: https://fonts.gstatic.com; " +
        "img-src 'self' data: blob: https://*.tile.openstreetmap.org; " +
        "connect-src 'self'; media-src 'self' blob:";

    public static void MapPublicHomeAssets(this WebApplication app)
    {
        app.MapGet("/migration/public/announcements.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/public/announcements.js"),"text/javascript")).AllowAnonymous();
        var manifestPath = Path.Combine(app.Environment.ContentRootPath, "Compatibility", "HomeAssets.json");
        var paths = JsonSerializer.Deserialize<string[]>(File.ReadAllText(manifestPath))!;
        var contentTypes = new FileExtensionContentTypeProvider();
        contentTypes.Mappings[".mjs"] = "text/javascript";
        foreach (var relativePath in paths)
        {
            var physicalPath = Path.Combine(app.Environment.WebRootPath,
                relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!contentTypes.TryGetContentType(relativePath, out var contentType))
                throw new InvalidOperationException("Unknown public asset type: " + relativePath);
            app.MapGet("/" + relativePath,
                () => Results.File(physicalPath, contentType, enableRangeProcessing: contentType == "video/mp4")).AllowAnonymous();
        }
    }
}
