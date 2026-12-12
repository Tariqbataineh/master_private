using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;
namespace Wusool.Web.Controllers;
[Authorize(Roles="Admin")]
public sealed class AdminPagesController:Controller
{
 [HttpGet("/admin/html/admin-tickets")]
 public IActionResult TicketsCanonical()=>Redirect("/admin/html/admin-tickets.html");
 [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
 public IActionResult Index()=>AdminRazorPages.Render(this,Request.Path.Value!);
}
