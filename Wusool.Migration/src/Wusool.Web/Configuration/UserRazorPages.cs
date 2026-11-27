using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Models.UserPages;

namespace Wusool.Web.Configuration;

public static class UserRazorPages
{
    public static IActionResult Render(Controller controller, string route, Guid? supportReceiptId = null)
    {
        var env = controller.HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
        var config = controller.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        if (controller.User.Identity?.IsAuthenticated != true) return controller.Challenge();
        if (!controller.User.IsInRole("User")) return controller.Forbid();
        var id = controller.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(id)) return controller.Forbid();
        var page = CompleteFrontendHosting.Inventory(env).Pages.SingleOrDefault(p => p.Role == "User" && p.Route == route);
        if (page is null) return controller.NotFound();
        var policy = AuthenticationFrontendHosting.Policy(new() { OrganizationRegistration = page.GoogleFrame });
        if (route == "/user/html/explore-places.html")
            policy = policy.Replace("img-src 'self' data: blob:;", "img-src 'self' data: blob: https://tile.openstreetmap.org;", StringComparison.Ordinal)
                .Replace("connect-src 'self';", "connect-src 'self' https://router.project-osrm.org/route/v1/driving/;", StringComparison.Ordinal);
        if(route is "/user/html/visual-navigation-start.html" or "/user/html/navigation-guidance.html") {policy=policy.Replace("script-src 'self';","script-src 'self' 'wasm-unsafe-eval';")+" worker-src 'self';";controller.Response.Headers["Permissions-Policy"]="camera=(self), microphone=(), geolocation=()";}
        controller.Response.Headers.ContentSecurityPolicy = policy;
        if(route is "/user/html/my-tickets.html" or "/user/html/my-visits.html" or "/user/html/visit-details.html" or "/org/html/visitor-tickets.html" or "/org/html/user-ticket-details.html") {var csp=controller.Response.Headers.ContentSecurityPolicy.ToString();csp=csp.Replace("script-src 'self';","script-src 'self' https://maps.googleapis.com https://maps.gstatic.com;").Replace("img-src 'self' data: blob:;","img-src 'self' data: blob: https://tile.openstreetmap.org https://maps.googleapis.com https://maps.gstatic.com;").Replace("connect-src 'self';","connect-src 'self' https://maps.googleapis.com https://maps.gstatic.com;");controller.Response.Headers.ContentSecurityPolicy=csp;controller.Response.Headers["Permissions-Policy"]="geolocation=(self)";controller.Response.Headers["Referrer-Policy"]="strict-origin-when-cross-origin";}
        controller.Response.Headers.CacheControl = "no-store";
        if(page.RazorView is null || page.RazorView != "Views/User/" + Path.GetFileNameWithoutExtension(page.Source) + ".cshtml")
            throw new InvalidOperationException("The approved compiled User view is not configured.");
        return controller.View("~/" + page.RazorView,
            new UserPageViewModel(route, id, controller.User.FindFirstValue(ClaimTypes.Email) ?? "", AccountFrontend.Enabled(env, config)) { SupportReceiptId = supportReceiptId, HtmlAttributes = page.HtmlAttributes ?? throw new InvalidOperationException("User HTML presentation metadata is missing."), BodyAttributes = page.BodyAttributes ?? throw new InvalidOperationException("User body presentation metadata is missing.") });
    }
}
