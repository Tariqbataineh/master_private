namespace Wusool.Web.Configuration;

public static class UserProfileHosting
{
    public static void MapUserProfileAssets(this WebApplication app)
    {
        foreach(var name in new[]{"app.js","store.js","components.js","ui.js","data.js","profile-hub.js"})
        {
            var file=Path.Combine(app.Environment.WebRootPath,"migration/user-profile",name);
            app.MapGet("/migration/user-profile/"+name,()=>Results.File(file,"text/javascript"))
                .RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        }
    }
}
