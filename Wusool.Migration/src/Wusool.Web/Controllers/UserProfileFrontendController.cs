using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;

namespace Wusool.Web.Controllers;

[Authorize(Roles="User")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserProfileFrontendController : Controller
{
    [HttpGet("/user/html/user-profile.html")]
    public IActionResult Index() => UserRazorPages.Render(this, "/user/html/user-profile.html");
}
