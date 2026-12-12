using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;

namespace Wusool.Web.Configuration;

public static partial class MvcPageRouting
{
    private static readonly object CanonicalRequest = new();
    private sealed record RouteDocument(string InternalPath, string LinkMap);
    private static readonly Dictionary<string, string> NamedPages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["/visitor/html/home.html"] = "/Home/Index",
        ["/visitor/html/login.html"] = "/Account/Login",
        ["/visitor/html/register.html"] = "/Account/Register",
        ["/account/forgot-password"] = "/Account/ForgotPassword",
        ["/account/reset-password"] = "/Account/ResetPassword",
        ["/org/html/organization-login.html"] = "/Organization/Login",
        ["/org/html/organization-register.html"] = "/Organization/Register",
        ["/org/activate-account.html"] = "/Organization/ActivateAccount",
        ["/admin/html/admin-login.html"] = "/Admin/Login"
    };

    [GeneratedRegex("^/(visitor|user|org|admin)/html/([a-z0-9]+(?:-[a-z0-9]+)*)\\.html$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PortalPage();

    public static void UseMvcPageRoutes(this WebApplication app)
    {
        var pages = new Lazy<(Dictionary<string, string> Canonical, Dictionary<string, string> Internal, string LinkMap)>(() =>
        {
            var canonical = new Dictionary<string, string>(NamedPages, StringComparer.OrdinalIgnoreCase);
            var documentPaths = CompleteFrontendHosting.Inventory(app.Environment).Pages
                .Where(page => page.NewHosting || page.RazorView != null)
                .Select(page => page.Route);
            var endpointPaths = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
                .OfType<RouteEndpoint>().Select(endpoint => "/" + endpoint.RoutePattern.RawText?.TrimStart('/'));
            foreach (var path in documentPaths.Concat(endpointPaths))
            {
                var match = PortalPage().Match(path);
                if (!match.Success || canonical.ContainsKey(path))
                    continue;

                var controller = match.Groups[1].Value.ToLowerInvariant() switch
                {
                    "visitor" => "Visitor",
                    "user" => "User",
                    "org" => "Organization",
                    _ => "Admin"
                };
                var slug = match.Groups[2].Value.ToLowerInvariant();
                var action = string.Concat(slug.Split('-').Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
                if (action.StartsWith(controller, StringComparison.Ordinal) && action.Length > controller.Length)
                    action = action[controller.Length..];

                canonical.Add(path, $"/{controller}/{action}");
            }
            var internalPaths = canonical.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);
            var linkMap = JsonSerializer.Serialize(canonical.ToDictionary(pair => pair.Key.ToLowerInvariant(), pair => pair.Value));
            return (canonical, internalPaths, linkMap);
        });

        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? "";
            // Business endpoints and asset requests do not need the document route catalog.
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length != 0 && segments.Length != 2 && !PortalPage().IsMatch(path))
            {
                await next();
                return;
            }

            var (canonical, internalPaths, linkMap) = pages.Value;
            if (canonical.TryGetValue(path, out var target))
            {
                context.Response.Redirect(context.Request.PathBase.ToUriComponent() + target + context.Request.QueryString.ToUriComponent(),
                    permanent: false, preserveMethod: true);
                return;
            }
            if (internalPaths.TryGetValue(path, out var internalPath))
            {
                // Run the existing controller, filters, and policy against their document route.
                context.Items[CanonicalRequest] = new RouteDocument(internalPath, linkMap);
                context.Request.Path = internalPath;
            }

            context.Response.OnStarting(() =>
            {
                var location = context.Response.Headers.Location.ToString();
                var pathBase = context.Request.PathBase.ToUriComponent();
                var origin = $"{context.Request.Scheme}://{context.Request.Host.ToUriComponent()}";
                var sameOriginAbsolute = location.StartsWith(origin + "/", StringComparison.OrdinalIgnoreCase);
                var prefix = sameOriginAbsolute ? origin : "";
                var local = location[prefix.Length..];
                if (local.StartsWith(pathBase + "/", StringComparison.Ordinal) && !local.StartsWith("//", StringComparison.Ordinal))
                {
                    var delimiter = local.IndexOfAny(['?', '#']);
                    var pathEnd = delimiter < 0 ? local.Length : delimiter;
                    if (canonical.TryGetValue(local[pathBase.Length..pathEnd], out var replacement))
                        context.Response.Headers.Location = prefix + pathBase + replacement + local[pathEnd..];
                }
                return Task.CompletedTask;
            });
            await next();
        });
    }

    public const string BrandingDirectory = "assets/branding";

    public static string PageHead(HttpContext context)
    {
        var pathBase = context.Request.PathBase.ToUriComponent();
        var brandingRoot = HtmlEncoder.Default.Encode(pathBase + "/" + BrandingDirectory);
        var branding = $"<link rel=\"icon\" href=\"{brandingRoot}/wusool-favicon.ico\"><link rel=\"stylesheet\" href=\"{brandingRoot}/branding.css\"><script defer src=\"{brandingRoot}/branding.js\"></script>";
        if (context.Items[CanonicalRequest] is not RouteDocument document)
            return branding;

        var pagePath = context.Request.PathBase.Add(new PathString(document.InternalPath)).ToUriComponent();
        return branding + $"<base href=\"{HtmlEncoder.Default.Encode(pagePath)}\"><script src=\"{HtmlEncoder.Default.Encode(pathBase)}/migration/frontend/page-routing.js?v=2\" data-path-base=\"{HtmlEncoder.Default.Encode(pathBase)}\" data-page-links=\"{HtmlEncoder.Default.Encode(document.LinkMap)}\"></script>";
    }

    public static string AddPageHead(string html, HttpContext context, string razorHead = "")
    {
        var head = html.IndexOf("<head>", StringComparison.OrdinalIgnoreCase);
        return head < 0 ? html : html.Insert(head + "<head>".Length, razorHead + PageHead(context));
    }
}
