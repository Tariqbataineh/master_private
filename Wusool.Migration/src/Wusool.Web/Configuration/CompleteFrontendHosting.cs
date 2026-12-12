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
        // The one design file (fonts + colors) and the self-hosted fonts it declares: public, every page needs them. Registered before the inventory loop below.
        foreach(var logo in new[]{"wusool-horizontal-dark.png","wusool-full-dark.png","wusool-icon-dark.png"}){var logoFile=Path.Combine(app.Environment.WebRootPath,"assets/branding",logo);app.MapGet("/assets/branding/"+logo,()=>Results.File(logoFile,"image/png")).AllowAnonymous();}
        foreach(var bs in new[]{"bootstrap.min.css","bootstrap.bundle.min.js"}){var bsFile=Path.Combine(app.Environment.WebRootPath,"assets/vendor/bootstrap-5.3.8",bs);app.MapGet("/assets/vendor/bootstrap-5.3.8/"+bs,()=>Results.File(bsFile,bs.EndsWith(".css")?"text/css":"text/javascript")).AllowAnonymous();}
        app.MapGet("/assets/wusool-design.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-design.css"),"text/css")).AllowAnonymous();
        foreach(var font in new[]{"fonts/inter-400.woff2","fonts/inter-500.woff2","fonts/inter-600.woff2","fonts/inter-700.woff2","cairo.ttf","cairo-600.ttf","cairo-700.ttf","cairo-800.ttf"}){var fontFile=Path.Combine(app.Environment.WebRootPath,"assets/wusool",font);app.MapGet("/assets/wusool/"+font,()=>Results.File(fontFile,font.EndsWith(".woff2")?"font/woff2":"font/ttf")).AllowAnonymous();}
        // The shared popup system (confirm/alert/prompt) every page loads through the _Design partial.
        app.MapGet("/assets/wusool-dialog.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-dialog.js"),"text/javascript")).AllowAnonymous();
        app.MapGet("/assets/wusool-chat.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-chat.js"),"text/javascript")).AllowAnonymous();
        app.MapGet("/assets/wusool-chat.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-chat.css"),"text/css")).AllowAnonymous();
        // Wusool AI assistant (global floating panel): public like the shared design file; every action it takes is authorised server-side.
        app.MapGet("/assets/wusool-voice.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-voice.js"),"text/javascript")).AllowAnonymous();
        app.MapGet("/assets/wusool-voice-fsm.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-voice-fsm.js"),"text/javascript")).AllowAnonymous();
        app.MapGet("/assets/wusool-barge.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-barge.js"),"text/javascript")).AllowAnonymous();
        app.MapGet("/assets/wusool-assistant.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-assistant.js"),"text/javascript")).AllowAnonymous();
        app.MapGet("/assets/wusool-assistant.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-assistant.css"),"text/css")).AllowAnonymous();
        // Avoid changing any previously mapped public/protected asset policy.
        var mapped=((IEndpointRouteBuilder)app).DataSources.SelectMany(s=>s.Endpoints).OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>().Select(e=>"/"+e.RoutePattern.RawText?.TrimStart('/')).ToHashSet(StringComparer.Ordinal);
        var types=new FileExtensionContentTypeProvider();types.Mappings[".mjs"]="text/javascript";types.Mappings[".md"]="text/plain";
        foreach(var a in inventory.Assets){var url="/"+a.Path;if(mapped.Contains(url))continue;if(!types.TryGetContentType(a.Path,out var type)){if(Path.GetFileName(a.Path)=="LICENSE")type="text/plain";else throw new InvalidOperationException("Unknown source asset type: "+a.Path);}var file=Path.Combine(app.Environment.WebRootPath,a.Path);var route=app.MapGet(url,()=>Results.File(file,type));if(a.Roles.Contains("Anonymous"))route.AllowAnonymous();else route.RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole(a.Path=="org/css/registration-pending.css"?a.Roles.Append("User").Distinct().ToArray():a.Roles));mapped.Add(url);}
        foreach(var file in Directory.EnumerateFiles(Path.Combine(app.Environment.WebRootPath,"migration/frontend"),"*.js",SearchOption.AllDirectories)){
            var path="/"+Path.GetRelativePath(app.Environment.WebRootPath,file).Replace('\\','/');var route=app.MapGet(path,()=>Results.File(file,"text/javascript"));
            if(path.Contains("/portal/"))route.RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));else route.AllowAnonymous();
        }
        app.MapGet("/migration/frontend/portal/orange-guide.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/orange-guide.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        app.MapGet("/migration/frontend/portal/catalog-compatibility.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/catalog-compatibility.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        // Visitor homepage redesign: scoped stylesheet and the hero photo.
        app.MapGet("/migration/frontend/portal/home-portal.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/home-portal.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        app.MapGet("/migration/frontend/portal/home-hero-night.webp",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/home-hero-night.webp"),"image/webp")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        app.MapGet("/migration/frontend/portal/portal-glass.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/portal-glass.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        app.MapGet("/migration/frontend/portal/visitor-reference.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/visitor-reference.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        foreach(var banner in new[]{"portal-banner-city.webp","portal-banner-citadel.webp"}){var file=Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal",banner);app.MapGet("/migration/frontend/portal/"+banner,()=>Results.File(file,"image/webp")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));}
        foreach (var file in Directory.EnumerateFiles(Path.Combine(app.Environment.WebRootPath, "migration/frontend/portal/reference-art"), "*.jpg"))
        {
            app.MapGet("/migration/frontend/portal/reference-art/" + Path.GetFileName(file), () => Results.File(file, "image/jpeg"))
                .RequireAuthorization(p => p.RequireAuthenticatedUser().RequireRole("User"));
        }
        // Shared dialog styles for every role (public pages included: login/registration dialogs).
        app.MapGet("/assets/wusool-dialogs.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-dialogs.css"),"text/css")).AllowAnonymous();
        app.MapGet("/assets/wusool-rail.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-rail.css"),"text/css")).AllowAnonymous();
        app.MapGet("/assets/wusool-redesign.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-redesign.css"),"text/css")).AllowAnonymous();
        app.MapGet("/assets/wusool-rail.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-rail.js"),"text/javascript")).AllowAnonymous();
        // Design system v2: mobile stacked-table labels for the three portal layouts (presentation only).
        app.MapGet("/assets/wu-table-labels.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wu-table-labels.js"),"text/javascript")).AllowAnonymous();
        app.MapGet("/assets/wusool-pass-scanner.js",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/wusool-pass-scanner.js"),"text/javascript")).RequireAuthorization();
        // Shared Track Visit modal styles (visitor portal + Organization/Admin bookings pages).
        app.MapGet("/assets/track-visit.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"assets/track-visit.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User","Organization","Admin"));
        app.MapGet("/migration/frontend/portal/visit-details-tracker.css",()=>Results.File(Path.Combine(app.Environment.WebRootPath,"migration/frontend/portal/visit-details-tracker.css"),"text/css")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole("User"));
        foreach(var (path,role) in new[]{("admin/components/admin-sidebar.html","Admin"),("org/components/organization-sidebar.html","Organization"),("org/html/organization-sidebar.html","Organization")}){
            if(mapped.Contains('/'+path)||!File.Exists(Path.Combine(app.Environment.WebRootPath,path)))continue;var file=Path.Combine(app.Environment.WebRootPath,path);app.MapGet('/'+path,()=>Results.File(file,"text/html")).RequireAuthorization(p=>p.RequireAuthenticatedUser().RequireRole(role));
        }
    }
}

