using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
namespace Wusool.Web.Configuration;
public static partial class AccountFrontend
{
 // Production is explicit opt-in; it uses the same HTTPS/Identity/CSRF path,
 // never the legacy browser-owned authentication adapter.
 public static bool Enabled(IHostEnvironment env,IConfiguration config)=>config.GetValue<bool?>("AccountIntegration:Enabled")??env.IsDevelopment();
 [GeneratedRegex("<script\\b[^>]*src=\"([^\"]+)\"[^>]*>\\s*</script>")]private static partial Regex Scripts();
 public static string Document(string html,string page,string? returnTo=null){
  var allowed=new[]{"interaction-theme.js","api-config.js","interaction-policy.js","service-registry.js","http-client.js","interaction-i18n.js","interactions.js","preferences.js","site.js","bootstrap.bundle.min.js","wusool-motion.js","wusool-experience.js","auth-cinematic.js","auto-translate.js"};
  html=Scripts().Replace(html,m=>allowed.Contains(m.Groups[1].Value.Split('/')[^1])?m.Value+(m.Groups[1].Value.EndsWith("/service-registry.js",StringComparison.Ordinal)?"<script src=\"/migration/accounts/page-runtime.js\"></script>":""):"");
  // Existing theme/validation scripts need the presentation helpers before parsing.
  html=html.Replace("<head>","<head><script src=\"/migration/accounts/preferences-memory.js\"></script><script src=\"/migration/accounts/boundary.js\"></script>",StringComparison.Ordinal);
  var role=page.StartsWith("admin/")?"Admin":page.StartsWith("org/")?"Organization":"User";
  var mode=page.EndsWith("organization-register.html")?"organization-register":page.EndsWith("register.html")?"register":page.EndsWith("forgot-password.html")?"forgot":page.EndsWith("reset-password.html")?"reset":"login";
  var destination=role=="User"?VisitorLoginIntegration.Destination(returnTo):ManagementLoginIntegration.Destination(role,returnTo);
  var script=mode=="register"?"/migration/registration/register.js":mode=="organization-register"?"/migration/accounts/organization-register.js":"/migration/accounts/auth.js";
  return html.Replace("</head>",$"<meta name=\"wusool-account-mode\" content=\"{mode}\"><meta name=\"wusool-management-role\" content=\"{role}\"><meta name=\"wusool-management-destination\" content=\"{HtmlEncoder.Default.Encode(destination)}\"></head>",StringComparison.Ordinal).Replace("</body>",$"<script src=\"{script}\"></script></body>",StringComparison.Ordinal);
 }
 public static void MapAccounts(this WebApplication app){
  if(!Enabled(app.Environment,app.Configuration))return;
  foreach(var file in Directory.EnumerateFiles(Path.Combine(app.Environment.WebRootPath,"migration/accounts"),"*.js")){
   var name=Path.GetFileName(file);if(name=="user-preferences.js")continue;app.MapGet("/migration/accounts/"+name,()=>Results.File(file,"text/javascript")).AllowAnonymous();
  }
  // Sign-in driveway scene (presentation only): scripts, styles and images, public like the login page.
  var sceneTypes=new Dictionary<string,string>{[".js"]="text/javascript",[".css"]="text/css",[".webp"]="image/webp"};
  foreach(var file in Directory.EnumerateFiles(Path.Combine(app.Environment.WebRootPath,"migration/accounts/login-scene"))){
   if(!sceneTypes.TryGetValue(Path.GetExtension(file),out var type))continue;
   app.MapGet("/migration/accounts/login-scene/"+Path.GetFileName(file),()=>Results.File(file,type)).AllowAnonymous();
  }
 }
}
