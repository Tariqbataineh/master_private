using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;

namespace Wusool.Web.Controllers;

[Authorize(Roles="User")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserNotificationsController : Controller
{
    [HttpGet("/user/html/notifications.html")]
    // The notifications page was retired: notifications live in the header dropdown. Old links land on Home with it open.
    public IActionResult Index() => Redirect("/user/html/user-dashboard.html#notifications");
}
