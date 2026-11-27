namespace Wusool.Web.Configuration;
// Published UI customization (theme/navigation/content/layout) was retired with the admin builders;
// pages are served exactly as authored.
public static class PortalUiHosting
{
 public static string Document(string html,string? path)=>html;
 public static void MapPortalUiAssets(this WebApplication app){app.MapGet("/migration/public/incidents.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/public/incidents.js"),"text/javascript")).RequireAuthorization();}
}
