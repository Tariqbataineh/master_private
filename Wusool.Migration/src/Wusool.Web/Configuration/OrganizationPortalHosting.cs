using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Wusool.Application.Catalog;
namespace Wusool.Web.Configuration;
public static class OrganizationPortalHosting
{
 public static void UseOrganizationPortalBoundary(this WebApplication app)=>app.Use(async(context,next)=>{
  if(context.Request.Path.StartsWithSegments("/org/html")&&context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null&&context.User.Identity?.IsAuthenticated==true&&context.User.IsInRole("Organization")){
   try{var member=await context.RequestServices.GetRequiredService<IOrganizationAccess>().ContextAsync(context.User.FindFirstValue(ClaimTypes.NameIdentifier)!,context.RequestAborted);if(member is null||member.OrganizationStatus!="active"||member.ApprovalStatus!="approved"){context.Response.StatusCode=403;await context.Response.WriteAsync("Verified active membership in an approved organization is required.");return;}}
   catch(Exception e)when(e is DbException or InvalidOperationException){context.Response.StatusCode=503;await context.Response.WriteAsync("Organization context unavailable.");return;}
  }
  // Opt-in navigation-only preview. The full subscription authorization policy
  // must additionally cover all business API aliases before production use.
  if(context.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>("OrganizationBillingGate:PreviewEnabled")&&
     context.Request.Method=="GET"&&
     context.Request.Path.StartsWithSegments("/org/html")&&
     context.User.Identity?.IsAuthenticated==true&&context.User.IsInRole("Organization")&&
     context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null)
  {
   var page=context.Request.Path.Value??"";
   var exempt=new[]{
    "/org/html/subscription-plans.html",
    "/org/html/subscription-checkout.html",
    "/org/html/subscription-management.html",
    "/org/html/payment-success.html",
    "/org/html/payment-failed.html"
   };
   if(!exempt.Contains(page,StringComparer.OrdinalIgnoreCase))
   {
    try
    {
     var owner=context.User.FindFirstValue(ClaimTypes.NameIdentifier);
     if(string.IsNullOrEmpty(owner)){context.Response.StatusCode=403;return;}
     var member=await context.RequestServices.GetRequiredService<IOrganizationAccess>().ContextAsync(owner,context.RequestAborted);
     if(member is null||member.OrganizationStatus!="active"||member.ApprovalStatus!="approved")
     {context.Response.StatusCode=403;await context.Response.WriteAsync("Approved organization membership required.");return;}
     var active=await context.RequestServices.GetRequiredService<Wusool.Application.Billing.ISubscriptions>().CurrentAsync(member.OrganizationId,context.RequestAborted);
     if(active is null)
     {context.Response.Redirect("/org/html/subscription-plans.html",permanent:false);return;}
    }
    catch(Exception e)when(e is DbException or InvalidOperationException)
    {context.Response.StatusCode=503;await context.Response.WriteAsync("Subscription status unavailable.");return;}
   }
  }
  await next();
 });
 public static string Document(string html){html=html.Replace("<head>","<head><meta name=\"wusool-server-portal\" content=\"Organization\"><script src=\"/migration/public/incidents.js\"></script>");
  html=html.Replace("<script src=\"/migration/frontend/boundary.js\"></script>","",StringComparison.Ordinal).Replace("<script src=\"/migration/frontend/shell.js\"></script>","",StringComparison.Ordinal);

  html=html.Replace("<script src=\"../../assets/http-client.js\"></script>","<script src=\"../../assets/http-client.js\"></script><script src=\"/migration/management/validation.js\"></script><script src=\"/migration/management/boundary.js\"></script><script src=\"/migration/organization/boundary.js\"></script><script src=\"/migration/management/page-runtime.js\"></script>",StringComparison.Ordinal);
  html=html.Replace("/migration/frontend/ticket-service-ui.js","/migration/organization/ticket-service-ui.js",StringComparison.Ordinal);
  html=html.Replace("/migration/frontend/recruitment-ui.js","/migration/organization/recruitment-ui.js",StringComparison.Ordinal).Replace("/migration/frontend/booking-tickets.js","/migration/organization/booking-tickets.js",StringComparison.Ordinal);
  return html.Replace("<script src=\"/migration/frontend/ui.js\"></script>","<script src=\"/migration/organization/start.js\"></script>",StringComparison.Ordinal);
 }
 public static void MapOrganizationPortalAssets(this WebApplication app){app.MapGet("/migration/organization/stripe-billing.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/organization/stripe-billing.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("Organization"));foreach(var (alias,source) in new[]{("onboarding-preferences.js","preferences-memory.js"),("onboarding-boundary.js","boundary.js"),("onboarding-runtime.js","page-runtime.js")}){var path=Path.Combine(app.Environment.WebRootPath,"migration/accounts",source);app.MapGet("/migration/organization/"+alias,()=>Results.File(path,"text/javascript")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User","Organization"));}foreach(var file in Directory.EnumerateFiles(Path.Combine(app.Environment.WebRootPath,"migration/organization"),"*.js")){var name=Path.GetFileName(file);var endpoint=app.MapGet("/migration/organization/"+name,()=>Results.File(file,"text/javascript"));if(name=="mvc-http.js")endpoint.AllowAnonymous();else if(name=="onboarding.js")endpoint.RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User","Organization"));else endpoint.RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("Organization"));}}
}
