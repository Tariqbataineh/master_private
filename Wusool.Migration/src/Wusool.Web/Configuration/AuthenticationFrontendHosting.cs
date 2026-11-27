using System.Text.Json;
using Microsoft.AspNetCore.StaticFiles;

namespace Wusool.Web.Configuration;

[AttributeUsage(AttributeTargets.Method)]
public sealed class AuthenticationFrontendCspAttribute : Attribute
{
    public bool OrganizationRegistration { get; set; }
    public bool UserRegistration { get; set; }
}

public static class AuthenticationFrontendHosting
{
    public const string ContentSecurityPolicy =
        "default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; " +
        "form-action 'self'; script-src 'self'; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "font-src 'self' data: https://fonts.gstatic.com; " +
        "connect-src 'self';";

    public static string Policy(AuthenticationFrontendCspAttribute page) => ContentSecurityPolicy +
        (page.UserRegistration ? " img-src 'self' data: blob: https://images.unsplash.com;" : " img-src 'self' data: blob:;") +
        (page.OrganizationRegistration ? " frame-src https://www.google.com;" : " frame-src 'none';");

    public static void MapAuthenticationFrontendAssets(this WebApplication app)
    {
        var paths = JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(
            app.Environment.ContentRootPath, "Compatibility", "AuthAssets.json")))!;
        var types = new FileExtensionContentTypeProvider();
        types.Mappings[".mjs"] = "text/javascript";
        foreach (var path in paths)
        {
            if (!types.TryGetContentType(path, out var contentType))
                throw new InvalidOperationException("Unknown authentication asset type: " + path);
            var physical = Path.Combine(app.Environment.WebRootPath, path.Replace('/', Path.DirectorySeparatorChar));
            app.MapGet("/" + path, () => Results.File(physical, contentType)).AllowAnonymous();
        }
    }
}
