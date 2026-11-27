using System.Text.Json;
using Microsoft.AspNetCore.StaticFiles;

namespace Wusool.Web.Configuration;

public static class AccountSettingsHosting
{
    public static void MapAccountSettingsAssets(this WebApplication app)
    {
        app.MapGet("/migration/accounts/user-preferences.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/accounts/user-preferences.js"),"text/javascript"))
            .RequireAuthorization(policy=>policy.RequireAuthenticatedUser().RequireRole("User"));
        var paths=JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(app.Environment.ContentRootPath,"Compatibility/AccountSettingsAssets.json")))!;
        var types=new FileExtensionContentTypeProvider();
        foreach(var path in paths)
        {
            // Earlier explicitly public assets retain their prior endpoints.
            var alreadyPublic=new[]{"HomeAssets.json","AuthAssets.json","DiscoveryAssets.json"}.Any(name=>
                JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(app.Environment.ContentRootPath,"Compatibility",name)))!.Contains(path));
            if(alreadyPublic)continue;
            if(!types.TryGetContentType(path,out var contentType))throw new InvalidOperationException("Unknown account-settings asset type.");
            var physical=Path.Combine(app.Environment.WebRootPath,path);
            app.MapGet('/'+path,()=>Results.File(physical,contentType)).RequireAuthorization(policy=>policy.RequireAuthenticatedUser().RequireRole("User"));
        }
    }
}
