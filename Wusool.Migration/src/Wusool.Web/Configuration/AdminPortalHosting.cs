using Microsoft.AspNetCore.Authorization;
namespace Wusool.Web.Configuration;
public static class AdminPortalHosting
{
 static readonly HashSet<string> Pages=["/admin/html/admin-recovery-center.html","/admin/html/admin-maintenance.html","/admin/html/admin-export-center.html","/admin/html/admin-dashboard.html","/admin/html/admin-branches.html","/admin/html/recruitment.html","/admin/html/admin-tickets.html","/admin/html/admin-subscriptions.html","/admin/html/admin-reviews.html","/admin/html/admin-settings.html","/admin/html/admin-reports.html","/admin/html/admin-users.html","/admin/html/admin-system-health.html","/admin/html/admin-announcements.html","/admin/html/admin-global-search.html","/admin/html/admin-error-center.html","/admin/html/admin-media-library.html","/admin/html/admin-security-center.html","/admin/html/admin-roles.html","/admin/html/admin-device-sessions.html","/admin/html/admin-audit-log.html"];
 public static string Document(string html,string route){if(!Pages.Contains(route))return html;
 html=html.Replace("<script src=\"/migration/frontend/boundary.js\"></script>","").Replace("<script src=\"/migration/frontend/shell.js\"></script>","");

 html=html.Replace("<head>","<head><script src=\"/migration/public/incidents.js\"></script><link rel=\"icon\" href=\"/migration/admin/favicon.ico\"><meta name=\"wusool-server-portal\" content=\"Admin\"><script src=\"/migration/admin/preferences-memory.js\"></script>");
 html=html.Replace("<script src=\"../../assets/http-client.js\"></script>","<script src=\"../../assets/http-client.js\"></script><script src=\"/migration/management/validation.js\"></script><script src=\"/migration/management/boundary.js\"></script><script src=\"/migration/admin/boundary.js\"></script><script src=\"/migration/management/page-runtime.js\"></script>");
 html=html.Replace("/migration/frontend/recruitment-ui.js","/migration/admin/recruitment-ui.js");
 return html.Replace("<script src=\"/migration/frontend/ui.js\"></script>","<script src=\"/migration/admin/start.js\"></script>");
 }
 public static void MapAdminPortalAssets(this WebApplication app){app.MapGet("/migration/admin/branch-actions.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/admin/branch-actions.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("Admin"));app.MapGet("/migration/admin/favicon.ico",()=>Results.File(Path.Combine(app.Environment.WebRootPath,MvcPageRouting.BrandingDirectory,"wusool-favicon.ico"),"image/x-icon")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("Admin"));foreach(var file in Directory.EnumerateFiles(Path.Combine(app.Environment.WebRootPath,"migration/admin"),"*.js")){app.MapGet("/migration/admin/"+Path.GetFileName(file),()=>Results.File(file,"text/javascript")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("Admin"));}}
}
