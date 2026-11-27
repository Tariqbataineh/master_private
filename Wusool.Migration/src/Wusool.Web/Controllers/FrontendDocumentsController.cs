using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;

namespace Wusool.Web.Controllers;

// Generic route handler for inventoried public (visitor) pages. All pages render compiled Razor views.
public sealed class FrontendDocumentsController(IWebHostEnvironment environment):Controller
{
    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public IActionResult Index()
    {
        // Resolve exclusively from the exact request path, never a supplied view/key.
        var page=CompleteFrontendHosting.Inventory(environment).Pages.SingleOrDefault(p=>p.NewHosting&&p.Route==Request.Path.Value);
        if(page is null)return NotFound();
        if(page.Source.StartsWith("visitor/html/",StringComparison.Ordinal))return PublicRazorPages.Render(this,page.Route);
        if(page.Source.StartsWith("org/html/",StringComparison.Ordinal))return OrganizationRazorPages.Render(this,page.Route);
        if(page.Source.StartsWith("admin/html/",StringComparison.Ordinal))return AdminRazorPages.Render(this,page.Route);
        if(page.Source.StartsWith("user/html/",StringComparison.Ordinal))return UserRazorPages.Render(this,page.Route);
        return NotFound();
    }
}
