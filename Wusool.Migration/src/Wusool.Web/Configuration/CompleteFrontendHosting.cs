using System.Text.Json;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.StaticFiles;

namespace Wusool.Web.Configuration;

public sealed record FrontendDocument(string Source,string Route,string? Role,bool NewHosting,string? View,bool GoogleFrame,string? RazorView=null,Dictionary<string,string>? HtmlAttributes=null,Dictionary<string,string>? BodyAttributes=null);
public sealed record FrontendAsset(string Path,string[] Roles);
public sealed record FrontendInventory(FrontendDocument[] Pages,FrontendAsset[] Assets);
public static class CompleteFrontendHosting
{
    // Deployment metadata is immutable for a running host. Keep separate snapshots
    // for separate hosts/test environments; never cache identity or business data.
    private static readonly ConditionalWeakTable<IWebHostEnvironment, Lazy<FrontendInventory>> Inventories = new();
    public static string? LoginFor(IWebHostEnvironment env,string path)=>Inventory(env).Pages.SingleOrDefault(p=>p.NewHosting&&p.Route==path)?.Role switch{"Organization"=>"/org/html/organization-login.html","Admin"=>"/admin/html/admin-login.html",_=>null};
    public static FrontendInventory Inventory(IWebHostEnvironment env) => Inventories.GetValue(env, static host =>
        new Lazy<FrontendInventory>(() => JsonSerializer.Deserialize<FrontendInventory>(
            File.ReadAllText(Path.Combine(host.ContentRootPath, "Compatibility/FrontendDocuments.json")),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new InvalidOperationException("Frontend inventory is missing."),
            LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    public static void MapCompleteFrontend(this WebApplication app)
    {
        var inventory=Inventory(app.Environment);
        foreach(var p in inventory.Pages.Where(p=>p.NewHosting&&p.Role!="User"&&p.Route!="/org/html/registration-pending.html")){
            var route=app.MapControllerRoute("frontend:"+p.Source,p.Route.TrimStart('/'),new{controller=p.Source.StartsWith("org/html/",StringComparison.Ordinal)?"OrganizationPages":p.Source.StartsWith("admin/html/",StringComparison.Ordinal)?"AdminPages":"FrontendDocuments",action="Index"});
            if(p.Role is null)route.AllowAnonymous();else route.RequireAuthorization(policy=>policy.RequireAuthenticatedUser().RequireRole(p.Role));
        }
        // Avoid changing any previously mapped public/protected asset policy.
        var mapped=((IEndpointRouteBuilder)app).DataSources.SelectMany(s=>s.Endpoints).OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>().Select(e=>"/"+e.RoutePattern.RawText?.TrimStart('/')).ToHashSet(StringComparer.Ordinal);
        var types=new FileExtensionContentTypeProvider();types.Mappings[".mjs"]="text/javascript";types.Mappings[".md"]="text/plain";
        foreach(var a in inventory.Assets){var url="/"+a.Path;if(mapped.Contains(url))continue;if(!types.TryGetContentType(a.Path,out var type)){if(Path.GetFileName(a.Path)=="LICENSE")type="text/plain";else throw new InvalidOperationException("Unknown source asset type: "+a.Path);}var file=Path.Combine(app.Environment.WebRootPath,a.Path);var route=app.MapGet(url,()=>Results.File(file,type));if(a.Roles.Contains("Anonymous"))route.AllowAnonymous();else route.RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole(a.Path=="org/css/registration-pending.css"?a.Roles.Append("User").Distinct().ToArray():a.Roles));mapped.Add(url);}
        foreach(var file in Directory.EnumerateFiles(Path.Combine(app.Environment.WebRootPath,"migration/frontend"),"*.js",SearchOption.AllDirectories)){
            var path="/"+Path.GetRelativePath(app.Environment.WebRootPath,file).Replace('\\','/');var route=app.MapGet(path,()=>Results.File(file,"text/javascript"));
            if(path.Contains("/portal/"))route.RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));else route.AllowAnonymous();
        }
        app.MapGet("/migration/frontend/portal/catalog-compatibility.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/catalog-compatibility.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        // Visitor homepage redesign: scoped stylesheet and the hero photo.
        app.MapGet("/migration/frontend/portal/home-portal.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/home-portal.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        app.MapGet("/migration/frontend/portal/home-hero-night.webp",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/home-hero-night.webp"),"image/webp")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        app.MapGet("/migration/frontend/portal/portal-glass.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/portal-glass.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        foreach(var banner in new[]{"portal-banner-city.webp","portal-banner-citadel.webp"}){var file=Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal",banner);app.MapGet("/migration/frontend/portal/"+banner,()=>Results.File(file,"image/webp")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));}
        // Shared dialog styles for every role (public pages included: login/registration dialogs).
        app.MapGet("/assets/wusool-dialogs.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-dialogs.css"),"text/css")).AllowAnonymous();
        app.MapGet("/assets/wusool-rail.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-rail.css"),"text/css")).AllowAnonymous();
        app.MapGet("/assets/wusool-rail.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-rail.js"),"text/javascript")).AllowAnonymous();
        app.MapGet("/assets/wusool-pass-scanner.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-pass-scanner.js"),"text/javascript")).RequireAuthorization();
        // Shared Track Visit modal styles (visitor portal + Organization/Admin bookings pages).
        app.MapGet("/assets/track-visit.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/track-visit.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User","Organization","Admin"));
        app.MapGet("/migration/frontend/portal/visit-details-tracker.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/visit-details-tracker.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        foreach(var (path,role) in new[]{("admin/components/admin-sidebar.html","Admin"),("org/components/organization-sidebar.html","Organization"),("org/html/organization-sidebar.html","Organization")}){
            if(mapped.Contains('/'+path)||!File.Exists(Path.Combine(app.Environment.WebRootPath,path)))continue;var file=Path.Combine(app.Environment.WebRootPath,path);app.MapGet('/'+path,()=>Results.File(file,"text/html")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole(role));
        }
    }
}

