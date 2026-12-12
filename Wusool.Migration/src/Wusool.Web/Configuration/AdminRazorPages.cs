using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Models.AdminPages;
namespace Wusool.Web.Configuration;
public static class AdminRazorPages
{
 public static IActionResult Render(Controller controller,string route){
  var env=controller.HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();var config=controller.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
  var page=CompleteFrontendHosting.Inventory(env).Pages.SingleOrDefault(p=>p.Source.StartsWith("admin/html/",StringComparison.Ordinal)&&p.Route==route);if(page is null)return controller.NotFound();
  if(page.Role!=null){if(controller.User.Identity?.IsAuthenticated!=true)return controller.Challenge();if(!controller.User.IsInRole("Admin")||string.IsNullOrEmpty(controller.User.FindFirstValue(ClaimTypes.NameIdentifier)))return controller.Forbid();}
  if(page.RazorView!="Views/Admin/"+Path.GetFileNameWithoutExtension(page.Source)+".cshtml")throw new InvalidOperationException("Compiled Admin view missing.");
  controller.Response.Headers.CacheControl="no-store";controller.Response.Headers.ContentSecurityPolicy=AuthenticationFrontendHosting.Policy(new(){OrganizationRegistration=page.GoogleFrame});var value=controller.Request.Query["returnTo"];
  return controller.View("~/"+page.RazorView,new AdminPageViewModel(route,controller.User.FindFirstValue(ClaimTypes.NameIdentifier),controller.User.FindFirstValue(ClaimTypes.Email)??"",AccountFrontend.Enabled(env,config),ManagementLoginIntegration.Destination("Admin",value.Count==1?value[0]:null)){ManagementLoginEnabled=controller.HttpContext.RequestServices.GetRequiredService<ManagementLoginIntegration>().Enabled,HtmlAttributes=page.HtmlAttributes!,BodyAttributes=page.BodyAttributes!});
 }
}
