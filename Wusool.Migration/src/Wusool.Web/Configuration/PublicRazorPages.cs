using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Models.PublicPages;
namespace Wusool.Web.Configuration;
public static class PublicRazorPages
{
 public static IActionResult Render(Controller controller,string route)
 {
  var env=controller.HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();var config=controller.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
  var page=CompleteFrontendHosting.Inventory(env).Pages.SingleOrDefault(p=>p.Route==route&&p.Source.StartsWith("visitor/html/",StringComparison.Ordinal)&&p.Role==null);
  if(page?.RazorView==null||!page.RazorView.StartsWith("Views/Public/",StringComparison.Ordinal)||!page.RazorView.EndsWith(".cshtml",StringComparison.Ordinal))return controller.NotFound();
  controller.Response.Headers.CacheControl="no-store";
  controller.Response.Headers.ContentSecurityPolicy=route.EndsWith("home.html",StringComparison.Ordinal)?PublicHomeHosting.ContentSecurityPolicy:route.EndsWith("accessibility-map.html",StringComparison.Ordinal)?DiscoveryFrontendHosting.Policy(new(){MapScript=true,MapFrame=true}):route.EndsWith("place-details.html",StringComparison.Ordinal)?DiscoveryFrontendHosting.Policy(new(){MapFrame=true}):AuthenticationFrontendHosting.Policy(new(){UserRegistration=route.EndsWith("register.html",StringComparison.Ordinal)});
  if(route.EndsWith("accessibility-map.html",StringComparison.Ordinal)){var policy=controller.Response.Headers.ContentSecurityPolicy.ToString();policy=policy.Replace("img-src 'self' data: blob:","img-src 'self' data: blob: https://tile.openstreetmap.org");controller.Response.Headers.ContentSecurityPolicy=policy;controller.Response.Headers["Permissions-Policy"]="geolocation=(self)";controller.Response.Headers["Referrer-Policy"]="strict-origin-when-cross-origin";}
  var returns=controller.Request.Query["returnTo"];
  return controller.View("~/"+page.RazorView,new PublicPageViewModel(route,AccountFrontend.Enabled(env,config),controller.HttpContext.RequestServices.GetRequiredService<VisitorLoginIntegration>().Enabled,controller.HttpContext.RequestServices.GetRequiredService<UserRegistrationIntegration>().Enabled,AccountFrontend.Enabled(env,config)?PublicContinuation.Destination(returns.Count==1?returns[0]:null):VisitorLoginIntegration.Destination(returns.Count==1?returns[0]:null)){HtmlAttributes=page.HtmlAttributes??new Dictionary<string,string>(),BodyAttributes=page.BodyAttributes??new Dictionary<string,string>()});
 }
 public static void MapAssets(WebApplication app){foreach(var file in Directory.EnumerateFiles(Path.Combine(app.Environment.WebRootPath,"migration/public/visitor"),"*.js")){app.MapGet("/migration/public/visitor/"+Path.GetFileName(file),()=>Results.File(file,"text/javascript")).AllowAnonymous();}}
}
