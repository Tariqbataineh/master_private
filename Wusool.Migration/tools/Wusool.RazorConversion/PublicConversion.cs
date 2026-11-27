using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Wusool.Web.Configuration;
internal static class PublicConversion
{
 sealed class Host:Microsoft.Extensions.Hosting.IHostEnvironment{public string EnvironmentName{get;set;}="Development";public string ApplicationName{get;set;}="Wusool.RazorConversion";public string ContentRootPath{get;set;}="";public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider{get;set;}=new Microsoft.Extensions.FileProviders.NullFileProvider();}
 static readonly HashSet<string> Present=new(StringComparer.Ordinal){"interaction-theme.js","api-config.js","interaction-policy.js","service-registry.js","interaction-i18n.js","interactions.js","preferences.js","site.js","bootstrap.bundle.min.js","leaflet.js","gsap.min.js","ScrollTrigger.min.js","premium-home.js","journey-home.js","journey-organizations.js","journey-organization-info.js","wusool-motion.js","wusool-experience.js","auto-translate.js","google-map.js","recruitment-policy.js","sort-filter.js"};
 static string Document(string html,string key){
  html=Regex.Replace(html,"<script\\b[^>]*src=\"([^\"]+)\"[^>]*>\\s*</script>",m=>{var src=m.Groups[1].Value;var file=src.Split('/')[^1];if(file=="home.js")return "<script src=\"/migration/public/visitor/home.js\"></script>";if(file=="service-registry.js")return m.Value+"<script src=\"/migration/public/visitor/runtime.js\"></script>";if(Present.Contains(file))return m.Value;return "";});
  html=html.Replace("<head>","<head><script src=\"/migration/public/visitor/boundary.js\"></script>");
  if(key is "login" or "register")html=html.Replace("</head>","<meta name=\"wusool-public-auth-unavailable\" content=\"true\"></head>");
  return PortalUiHosting.Document(html,"/visitor/html/"+key+".html").Replace("</body>","<script defer src=\"/migration/public/visitor/start.js\"></script>"+(key=="home"?"<script src=\"/migration/public/announcements.js\"></script>":"")+"</body>");
 }
 public static void Run(string root){var manifest=Path.Combine(root,"Compatibility/FrontendDocuments.json");var json=JsonNode.Parse(File.ReadAllText(manifest))!;var records=new List<object>();
  foreach(var p in json["pages"]!.AsArray().Where(n=>n!["source"]!.GetValue<string>().StartsWith("visitor/html/",StringComparison.Ordinal))){var source=p!["source"]!.GetValue<string>();var key=Path.GetFileNameWithoutExtension(source);var file=key=="home"?"Views/Public/Home.html":"Views/Public/"+key+".html";var html=File.ReadAllText(Path.Combine(root,file));var off=Document(html,key);var variants=new List<(string condition,string html)>();
   if(key is "login" or "register"){variants.Add(("Model.AccountIntegrationEnabled",AccountFrontend.Document(html,source).Replace("/user/html/account-settings.html","__WUSOOL_RETURN__")));if(key=="login"){var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"VisitorLoginIntegration:Enabled","true"}}).Build();variants.Add(("Model.LoginPilotEnabled",new VisitorLoginIntegration(new Host(),config).Document(html).Replace("/user/html/account-settings.html","__WUSOOL_RETURN__")));}else{var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"UserRegistrationIntegration:Enabled","true"}}).Build();variants.Add(("Model.RegistrationEnabled",new UserRegistrationIntegration(new Host(),config).Document(html)));}}
   variants.Add(("",off));string Extract(string value,string tag)=>Regex.Match(value,"<"+tag+"\\b[^>]*>([\\s\\S]*?)</"+tag+">",RegexOptions.IgnoreCase).Groups[1].Value;
   string Escape(string value)=>value.Replace("@","@@").Replace("__WUSOOL_RETURN__","@Model.ReturnDestination");
   string Part(string tag){if(variants.Count==1)return Escape(Extract(off,tag));return string.Join("\n",variants.Select((v,i)=>(i==0?"@if ("+v.condition+") {":v.condition!=""?"else if ("+v.condition+") {":"else {")+"\n"+Escape(Extract(v.html,tag))+"\n}"));}
   Dictionary<string,string> Attr(string tag)=>Regex.Matches(Regex.Match(html,"<"+tag+"\\b([^>]*)>",RegexOptions.IgnoreCase).Groups[1].Value,"([\\w:-]+)\\s*=\\s*\"([^\"]*)\"").ToDictionary(m=>m.Groups[1].Value,m=>m.Groups[2].Value);
   var view="Views/Public/"+(key=="home"?"Home":key)+".cshtml";p["razorView"]=view;p["htmlAttributes"]=JsonSerializer.SerializeToNode(Attr("html"));p["bodyAttributes"]=JsonSerializer.SerializeToNode(Attr("body"));File.WriteAllText(Path.Combine(root,view),"@model Wusool.Web.Models.PublicPages.PublicPageViewModel\n@{ Layout=\"~/Views/Shared/_PublicLayout.cshtml\"; }\n@section Head {\n"+Part("head")+"\n}\n"+Part("body"));records.Add(new{source,route=p["route"]!.GetValue<string>(),view});
  }
  File.WriteAllText(manifest,json.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));var evidence=Path.Combine(root,"../../compatibility/public-razor-mvc");Directory.CreateDirectory(evidence);File.WriteAllText(Path.Combine(evidence,"views.json"),JsonSerializer.Serialize(records,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("Compiled Public view sources generated: "+records.Count);
 }
}
