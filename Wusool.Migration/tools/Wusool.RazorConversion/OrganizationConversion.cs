using Microsoft.Extensions.Configuration;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Wusool.Web.Configuration;
internal static class OrganizationConversion
{
 private sealed class ConversionHost:Microsoft.Extensions.Hosting.IHostEnvironment {
  public string EnvironmentName {get;set;}="Development";public string ApplicationName {get;set;}="Wusool.RazorConversion";public string ContentRootPath {get;set;}="";public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider {get;set;}=new Microsoft.Extensions.FileProviders.NullFileProvider();
 }
 public static void Run(string root)
 {
  var manifest=Path.Combine(root,"Compatibility/FrontendDocuments.json");var json=JsonNode.Parse(File.ReadAllText(manifest))!;var records=new List<object>();
  foreach(var p in json["pages"]!.AsArray().Where(p=>p!["source"]!.GetValue<string>().StartsWith("org/html/",StringComparison.Ordinal)))
  {
   var source=p!["source"]!.GetValue<string>();var key=Path.GetFileNameWithoutExtension(source);var route=p["route"]!.GetValue<string>();
   var html=File.ReadAllText(Path.Combine(root,"Views/Organization/"+key+".html"));var anonymous=p["role"] is null;
   if(!anonymous && p["newHosting"]!.GetValue<bool>())html=OrganizationPortalHosting.Document(html);
   if(!anonymous&&!html.Contains("/migration/organization/boundary.js",StringComparison.Ordinal))html=html.Replace("<script src=\"/migration/management/boundary.js\"></script>","<script src=\"/migration/management/boundary.js\"></script><script src=\"/migration/organization/boundary.js\"></script>");
   if(key=="visitor-tickets")html=html.Replace("<script src=\"/migration/organization/booking-tickets.js\"></script>","<script src=\"/migration/organization/ticket-service-ui.js\"></script><script src=\"/migration/organization/booking-tickets.js\"></script>");
   if(key=="organization-dashboard")html=html.Replace("</body>","<script src=\"/migration/public/announcements.js\"></script></body>");
   if(key=="registration-pending")html=AccountFrontend.Document(html,source).Replace("/migration/accounts/preferences-memory.js","/migration/organization/onboarding-preferences.js").Replace("/migration/accounts/boundary.js","/migration/organization/onboarding-boundary.js").Replace("/migration/accounts/page-runtime.js","/migration/organization/onboarding-runtime.js").Replace("<script src=\"/migration/accounts/auth.js\"></script>","").Replace("</body>","<script src=\"/migration/organization/onboarding.js\"></script></body>");
   if(key=="branch-submission-success")html=html.Replace("Branch Submitted Successfully","Branch Submission Status").Replace("Branch Submitted | Wusool","Branch Review Status | Wusool").Replace("Pending Review","Review status loading").Replace("Your branch was sent to the Wusool admin team.","Submission is not confirmed until the server record is loaded.").Replace("timeline-item completed","timeline-item");
   var enabled=anonymous?AccountFrontend.Document(html,source):key=="registration-pending"?html:PortalUiHosting.Document(html,route);
   var off=anonymous?LegacyFrontendIsolation.Document(html):enabled;
   string Prepare(string text)=>text.Replace("../../assets/http-client.js","/migration/organization/mvc-http.js").Replace("/assets/http-client.js","/migration/organization/mvc-http.js");
   enabled=Prepare(enabled);off=Prepare(off);
   var head=Regex.Match(enabled,@"<head[^>]*>([\s\S]*?)</head>",RegexOptions.IgnoreCase);var body=Regex.Match(enabled,@"<body\b([^>]*)>([\s\S]*)</body>",RegexOptions.IgnoreCase);var doc=Regex.Match(enabled,@"<html\b([^>]*)>",RegexOptions.IgnoreCase);
   if(!head.Success||!body.Success||!doc.Success)throw new InvalidOperationException(source);
   Dictionary<string,string> Attributes(string text)=>Regex.Matches(text,@"([\w:-]+)\s*=\s*""([^""]*)""").ToDictionary(m=>m.Groups[1].Value,m=>m.Groups[2].Value);
   p["razorView"]="Views/Organization/"+key+".cshtml";p["htmlAttributes"]=JsonSerializer.SerializeToNode(Attributes(doc.Groups[1].Value));p["bodyAttributes"]=JsonSerializer.SerializeToNode(Attributes(body.Groups[1].Value));
   string Escape(string text)=>text.Replace("@","@@");string Part(string text,string tag)=>Regex.Match(text,"<"+tag+@"\b[^>]*>([\s\S]*?)</"+tag+">",RegexOptions.IgnoreCase).Groups[1].Value;
   var heads=Escape(head.Groups[1].Value);var bodies=Escape(body.Groups[2].Value);
   if(anonymous){heads="@if(Model.AccountIntegrationEnabled) {\n"+heads+"\n} else {\n"+Escape(Part(off,"head"))+"\n}";bodies="@if(Model.AccountIntegrationEnabled) {\n"+bodies+"\n} else {\n"+Escape(Part(off,"body"))+"\n}";}
   if(key=="organization-login"){
    var config=new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ManagementLoginIntegration:Enabled","true"}}).Build();
    var management=Prepare(new ManagementLoginIntegration(new ConversionHost(),config).Document(html,"Organization",null));
    heads=heads.Replace("} else {","} else if(Model.ManagementLoginEnabled) {\n"+Escape(Part(management,"head"))+"\n} else {");
    bodies=bodies.Replace("} else {","} else if(Model.ManagementLoginEnabled) {\n"+Escape(Part(management,"body"))+"\n} else {");
   }
   heads=heads.Replace("name=\"wusool-management-destination\" content=\"/org/html/branches.html\"","name=\"wusool-management-destination\" content=\"@Model.ReturnDestination\"");
   heads+="\n<meta name=\"wusool-renderer\" content=\"organization-razor-mvc\">\n";if(!anonymous)heads+="<meta name=\"wusool-host-identity\" content=\"@Model.IdentityJson\">\n";
   File.WriteAllText(Path.Combine(root,"Views/Organization/"+key+".cshtml"),"@model Wusool.Web.Models.OrganizationPages.OrganizationPageViewModel\n@{ Layout = \"~/Views/Shared/_OrganizationLayout.cshtml\"; }\n@section Head {\n"+heads+"\n}\n"+bodies);
   records.Add(new{route,view=p["razorView"]!.GetValue<string>(),source,protectedPage=!anonymous,rawHtmlWrapper=false});
  }
  File.WriteAllText(manifest,json.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));var evidence=Path.GetFullPath(Path.Combine(root,"../../compatibility/organization-razor-mvc"));Directory.CreateDirectory(evidence);File.WriteAllText(Path.Combine(evidence,"views.json"),JsonSerializer.Serialize(records,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"Generated {records.Count} compiled Organization Razor views; no database access.");
 }
}
