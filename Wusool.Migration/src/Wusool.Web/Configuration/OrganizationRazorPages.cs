using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Models.OrganizationPages;

namespace Wusool.Web.Configuration;

public static class OrganizationRazorPages
{
    public static IActionResult Render(Controller controller, string route, bool verifiedOnboarding=false)
    {
        var env = controller.HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
        var config = controller.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var page = CompleteFrontendHosting.Inventory(env).Pages.SingleOrDefault(p => p.Source.StartsWith("org/html/",StringComparison.Ordinal) && p.Route == route);
        if (page is null) return controller.NotFound();
        if (page.Role is not null)
        {
            if (controller.User.Identity?.IsAuthenticated != true) return controller.Challenge();
            if ((!controller.User.IsInRole("Organization") && !(verifiedOnboarding && route=="/org/html/registration-pending.html" && controller.User.IsInRole("User"))) || string.IsNullOrWhiteSpace(controller.User.FindFirstValue(ClaimTypes.NameIdentifier))) return controller.Forbid();
            // Approved active membership is also enforced by OrganizationPortalBoundary.
        }
        if (page.RazorView != "Views/Organization/" + Path.GetFileNameWithoutExtension(page.Source) + ".cshtml")
            throw new InvalidOperationException("Compiled Organization view is not configured.");
        controller.Response.Headers.ContentSecurityPolicy = AuthenticationFrontendHosting.Policy(new() { OrganizationRegistration = page.GoogleFrame || route.EndsWith("organization-register.html",StringComparison.Ordinal) });
        if(route is "/org/html/branch-photos.html" or "/org/html/branch-ai-review.html")controller.Response.Headers.ContentSecurityPolicy += " media-src 'self' blob:;";
        if(route is "/user/html/my-tickets.html" or "/user/html/my-visits.html" or "/user/html/visit-details.html" or "/org/html/visitor-tickets.html" or "/org/html/user-ticket-details.html") {var csp=controller.Response.Headers.ContentSecurityPolicy.ToString();csp=csp.Replace("script-src 'self';","script-src 'self' https://maps.googleapis.com https://maps.gstatic.com;").Replace("img-src 'self' data: blob:;","img-src 'self' data: blob: https://tile.openstreetmap.org https://maps.googleapis.com https://maps.gstatic.com;").Replace("connect-src 'self';","connect-src 'self' https://maps.googleapis.com https://maps.gstatic.com;");controller.Response.Headers.ContentSecurityPolicy=csp;controller.Response.Headers["Permissions-Policy"]="geolocation=(self)";controller.Response.Headers["Referrer-Policy"]="strict-origin-when-cross-origin";}
        controller.Response.Headers.CacheControl = "no-store";
        var values = controller.Request.Query["returnTo"];
        return controller.View("~/" + page.RazorView, new OrganizationPageViewModel(route,
            controller.User.FindFirstValue(ClaimTypes.NameIdentifier), controller.User.FindFirstValue(ClaimTypes.Email) ?? "",
            AccountFrontend.Enabled(env, config), ManagementLoginIntegration.Destination("Organization",values.Count == 1 ? values[0] : null))
        { ManagementLoginEnabled = controller.HttpContext.RequestServices.GetRequiredService<ManagementLoginIntegration>().Enabled, PortalRole = verifiedOnboarding && !controller.User.IsInRole("Organization") ? "User" : "Organization", HtmlAttributes = page.HtmlAttributes ?? throw new InvalidOperationException("Missing document metadata."), BodyAttributes = page.BodyAttributes ?? throw new InvalidOperationException("Missing body metadata.") });
    }
}
