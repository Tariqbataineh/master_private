using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;

namespace Wusool.Web.Controllers;

[Authorize(Roles="User")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserAccessibilityPreferencesController : Controller
{
    [HttpGet("/user/html/accessibility-preferences.html")]
    // Merged into the single profile page (tab #access).
    public IActionResult Index() => Redirect("/user/html/user-profile.html#access");
}
