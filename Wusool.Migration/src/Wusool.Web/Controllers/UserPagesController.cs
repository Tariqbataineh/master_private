using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;

namespace Wusool.Web.Controllers;

[Authorize(Roles = "User")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UserPagesController : Controller
{
    [HttpGet("/user/html/{document}.html")]
    public IActionResult Index(string document) => UserRazorPages.Render(this, Request.Path.Value!);
}
