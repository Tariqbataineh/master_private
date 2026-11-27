using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;

namespace Wusool.Web.Controllers.OrganizationPortal;

// Exact routes and their authorization metadata are mapped from the immutable page inventory.
public sealed class OrganizationPagesController : Controller
{
    [HttpGet, ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
    public IActionResult Index() => OrganizationRazorPages.Render(this,Request.Path.Value!);
}

