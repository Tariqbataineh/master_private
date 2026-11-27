using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Wusool.Web.Controllers;

[AllowAnonymous]
public sealed class HomeController : Controller
{
    public IActionResult Index() => Redirect("/visitor/html/home.html");

    [Route("/error")]
    [IgnoreAntiforgeryToken] // Error re-execution must handle failed POST requests.
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        var originalPath = HttpContext.Features.Get<IExceptionHandlerPathFeature>()?.Path;
        if (originalPath?.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) == true)
        {
            return Problem(statusCode: 500, title: "An unexpected error occurred.");
        }
        return View("Error");
    }
}
