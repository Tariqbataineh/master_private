using System.Text.Json;
using Microsoft.AspNetCore.StaticFiles;

namespace Wusool.Web.Configuration;

public static class ManagementFrontendHosting
{
    public static string? LoginFor(string path)=>path switch{
        "/admin/html/admin-organizations.html" or "/admin/html/admin-audit-log.html" or "/admin/html/account-data-review.html"=>"/admin/html/admin-login.html",
        "/org/html/branches.html" or "/org/html/add-branch.html" or "/org/html/edit-branch.html" or "/org/html/branch-working-hours.html" or "/org/html/notifications.html"=>"/org/html/organization-login.html",
        _=>null};
    private sealed record Asset(string Source,string Target,string Sha256,string[] Roles);
    public static void MapManagementFrontend(this WebApplication app)
    {
        var folder=Path.Combine(app.Environment.ContentRootPath,"Compatibility");
        var existing=new HashSet<string>(StringComparer.Ordinal);
        foreach(var file in new[]{"HomeAssets.json","AuthAssets.json","DiscoveryAssets.json","AccountSettingsAssets.json"})
            existing.UnionWith(JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(folder,file)))!);
        var assets=JsonSerializer.Deserialize<Asset[]>(File.ReadAllText(Path.Combine(folder,"ManagementAssets.json")),new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var types=new FileExtensionContentTypeProvider();
        foreach(var asset in assets)
        {
            if(existing.Contains(asset.Source))continue;
            if(!types.TryGetContentType(asset.Source,out var type))throw new InvalidOperationException("Unknown management asset type.");
            var physical=Path.Combine(app.Environment.WebRootPath,asset.Source);
            // Organization Settings also consumes this immutable shared stylesheet.
            // Keep it authenticated; no page or API privilege is expanded.
            var roles=asset.Source=="assets/hours-approval.css"?asset.Roles.Append("Organization").Distinct().ToArray():asset.Roles;
            app.MapGet('/'+asset.Source,()=>Results.File(physical,type)).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole(roles));
        }
        foreach(var name in new[]{"boundary.js","validation.js","page-runtime.js","live.js","admin-core.js","admin-sidebar.js","admin-organizations.js","admin-audit-log.js","account-data-review.js","branches.js","add-branch.js","edit-branch.js","branch-working-hours.js","notifications.js","location-runtime.js","organization-sidebar.js","organization-visual-unifier.js"})
        {
            var physical=Path.Combine(app.Environment.WebRootPath,"migration/management",name);
            app.MapGet("/migration/management/"+name,()=>Results.File(physical,"text/javascript")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("Organization","Admin"));
        }
    }
}
