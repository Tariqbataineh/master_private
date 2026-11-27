using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;

namespace Wusool.Web.Controllers;

[Authorize(Roles="User")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserAccountSettingsController : Controller
{
    [HttpGet("/user/html/account-settings.html")]
    // Merged into the single profile page (tab #display).
    public IActionResult Index() => Redirect("/user/html/user-profile.html#display");
}
