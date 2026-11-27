namespace Wusool.Web.Configuration;

public static class NotificationsHosting
{
    public static void MapNotificationsAssets(this WebApplication app)
    {
      app.MapGet("/migration/support/tickets.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/support/tickets.js"),"text/javascript")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
      app.MapGet("/migration/accessibility-preferences/needs-editor.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/accessibility-preferences/needs-editor.js"),"text/javascript")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
      foreach(var module in new[]{"notifications","support","accessibility-preferences"})
        foreach(var name in new[]{"app.js","store.js","components.js","ui.js","data.js"})
        {
            var file=Path.Combine(app.Environment.WebRootPath,"migration",module,name);
            app.MapGet("/migration/"+module+"/"+name,()=>Results.File(file,"text/javascript"))
                .RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        }
    }
}
