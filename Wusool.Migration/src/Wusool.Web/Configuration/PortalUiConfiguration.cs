using System.Text.Json;
using System.Text.RegularExpressions;
using Wusool.Application.Catalog;
namespace Wusool.Web.Configuration;
public sealed record PortalContentInput(string PageTitle,string PageDescription);
public sealed record PortalNavigationItem(string Label,string Href,bool Visible);
public sealed record PortalNavigationInput(IReadOnlyList<PortalNavigationItem> Items,bool ShowLabelsOnMobile=true);
public sealed record PortalThemeInput(string PrimaryColor,string SidebarColor,string BackgroundColor,int CardRadius);
public static class PortalUiConfiguration
{
 public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,RespectNullableAnnotations=true,RespectRequiredConstructorParameters=true};
 public static readonly string[] ContentRoutes=["/user/html/user-dashboard.html","/org/html/organization-dashboard.html","/org/html/help-support.html"];
 public static void Language(string language){if(language is not("en" or "ar"))throw new ResourceFailure(400,"VALIDATION_ERROR","Explicit EN/AR language required.");}
 public static void ContentRoute(string route){if(!ContentRoutes.Contains(route,StringComparer.Ordinal))throw new ResourceFailure(400,"UNSUPPORTED_TARGET","No confirmed active content target for this page.");}
 public static string Portal(string portal)=>portal switch{"user"=>"user","organization"=>"org","visitor"=>"visitor",_=>throw new ResourceFailure(400,"VALIDATION_ERROR","Unsupported portal.")};
 public static string NavigationRoute(IWebHostEnvironment env,string portal,string value){var area=Portal(portal);if(string.IsNullOrWhiteSpace(value)||value.Length>500||value.Any(char.IsControl)||value.Contains('\\')||value.StartsWith("//",StringComparison.Ordinal)||Regex.IsMatch(value,"%(?![a-fA-F0-9]{2})"))throw new ResourceFailure(400,"INVALID_ROUTE","Safe local menu URL required.");
 var path=value.Split('?', '#')[0];if(path.Contains('%')||!(path.StartsWith("/"+area+"/html/",StringComparison.Ordinal)||Regex.IsMatch(path,@"^(\./)?[A-Za-z0-9-]+\.html$")))throw new ResourceFailure(400,"INVALID_ROUTE","Only exact existing routes in this portal are accepted.");
 if(!Uri.TryCreate(new Uri("https://wusool.invalid/"+area+"/html/"),value,out var uri)||uri.Host!="wusool.invalid"||uri.Scheme!="https"||!CompleteFrontendHosting.Inventory(env).Pages.Any(p=>p.Route==uri.AbsolutePath&&p.Source.StartsWith(area+"/html/",StringComparison.Ordinal)))throw new ResourceFailure(400,"INVALID_ROUTE","Menu destination is not hosted in this portal.");var canonical=uri.AbsolutePath+uri.Query+uri.Fragment;if(canonical.Length>500)throw new ResourceFailure(400,"INVALID_ROUTE","Normalized menu URL exceeds storage limit.");return canonical;
 }
 public static T Decode<T>(string value){try{return JsonSerializer.Deserialize<T>(value,Json)??throw new JsonException();}catch(JsonException){throw new ResourceFailure(503,"INVALID_CONFIGURATION","Stored configuration requires review; no local fallback used.");}}
}
