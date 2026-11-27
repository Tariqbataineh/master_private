using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Text.Json;
using Wusool.Web.Configuration;
if(args.Length==2 && args[0]=="--public") { PublicConversion.Run(Path.GetFullPath(args[1])); return; }
if(args.Length==2 && args[0]=="--organization") { OrganizationConversion.Run(Path.GetFullPath(args[1])); return; }
var root=Path.GetFullPath(args.Single());
var inventory=JsonSerializer.Deserialize<FrontendInventory>(File.ReadAllText(Path.Combine(root,"Compatibility/FrontendDocuments.json")),new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
var special=new Dictionary<string,string>{["account-settings"]="AccountSettings",["user-profile"]="Profile",["accessibility-preferences"]="AccessibilityPreferences",["notifications"]="Notifications",["help-support"]="Help",["support-request"]="Support"};
var output=Path.Combine(root,"Views/User");Directory.CreateDirectory(output);
var records=new List<object>();
var metadata=JsonNode.Parse(File.ReadAllText(Path.Combine(root,"Compatibility/FrontendDocuments.json")))!;
foreach(var p in inventory.Pages.Where(p=>p.Source.StartsWith("user/html/",StringComparison.Ordinal))){
 var key=Path.GetFileNameWithoutExtension(p.Source);var source=special.TryGetValue(key,out var name)?"Views/User/"+name+".html":p.View??throw new InvalidOperationException(p.Route);
 var html=File.ReadAllText(Path.Combine(root,source));if(!special.ContainsKey(key))html=UserPortalFrontend.Document(html,p.Route);
 if(key=="user-dashboard")html=html.Replace("</body>","<script src=\"/migration/public/announcements.js\"></script></body>",StringComparison.Ordinal);
 if(key=="visit-details")html=html.Replace("</head>","<link rel=\"stylesheet\" href=\"/migration/frontend/portal/visit-details-tracker.css\"></head>");
 html=PortalUiHosting.Document(html,p.Route);
 html=html.Replace("../../assets/http-client.js","/migration/frontend/portal/mvc-http.js").Replace("/assets/http-client.js","/migration/frontend/portal/mvc-http.js");
 if(key=="user-dashboard-legacy")html=System.Text.RegularExpressions.Regex.Replace(html,"(class=\"summary-value mb-0\">)[0-9]+(</p>)","$1—$2");
 // Static markup is compiled by Razor; literal @ characters must be escaped.
 html=html.Replace("@","@@",StringComparison.Ordinal);
 html=html.Replace("</head>","@await Html.PartialAsync(\"~/Views/Shared/_Context.cshtml\", Model)\n</head>",StringComparison.Ordinal);
 if(key is "user-profile" or "account-settings")html=html.Replace("<head>","<head>\n@if (Model.AccountIntegrationEnabled) {<script src=\"/migration/accounts/preferences-memory.js\"></script>}\n",StringComparison.Ordinal);
 if(key=="account-settings")html=html.Replace("</body>","@if (Model.AccountIntegrationEnabled) {<script src=\"/migration/accounts/settings-security.js\"></script>}\n</body>",StringComparison.Ordinal);
 if(key=="support-request")html=html.Replace("</body>","@await Html.PartialAsync(\"~/Views/Shared/_SupportCommand.cshtml\", Model)\n</body>");
 var head=Regex.Match(html,@"<head[^>]*>([\s\S]*?)</head>",RegexOptions.IgnoreCase);
 var body=Regex.Match(html,@"<body\b([^>]*)>([\s\S]*)</body>",RegexOptions.IgnoreCase);
 var documentTag=Regex.Match(html,@"<html\b([^>]*)>",RegexOptions.IgnoreCase);
 if(!head.Success||!body.Success||!documentTag.Success)throw new InvalidOperationException("Expected one original complete document: "+p.Route);
 Dictionary<string,string> Attributes(string value)=>Regex.Matches(value,@"([\w:-]+)\s*=\s*""([^""]*)""").ToDictionary(m=>m.Groups[1].Value,m=>m.Groups[2].Value,StringComparer.Ordinal);
 var node=metadata["pages"]!.AsArray().Single(n=>n!["route"]!.GetValue<string>()==p.Route)!;
 node["razorView"]="Views/User/"+key+".cshtml";node["htmlAttributes"]=JsonSerializer.SerializeToNode(Attributes(documentTag.Groups[1].Value));node["bodyAttributes"]=JsonSerializer.SerializeToNode(Attributes(body.Groups[1].Value));
 File.WriteAllText(Path.Combine(output,key+".cshtml"),"@model Wusool.Web.Models.UserPages.UserPageViewModel\n@{ Layout = \"~/Views/Shared/_UserLayout.cshtml\"; }\n@section Head {\n"+head.Groups[1].Value+"\n}\n"+body.Groups[2].Value);

 records.Add(new{p.Route,view="~/Views/User/"+key+".cshtml",derivedFrom=source,rawHtmlWrapper=false});
}
var shared=Path.Combine(root,"Views/Shared");Directory.CreateDirectory(shared);
File.WriteAllText(Path.Combine(shared,"_Context.cshtml"),"@model Wusool.Web.Models.UserPages.UserPageViewModel\n<meta name=\"wusool-host-identity\" content=\"@Model.IdentityJson\">\n<meta name=\"wusool-renderer\" content=\"razor-mvc\">\n");
var evidence=Path.Combine(root,"../../compatibility/user-razor-mvc");Directory.CreateDirectory(evidence);File.WriteAllText(Path.Combine(evidence,"views.json"),JsonSerializer.Serialize(records,new JsonSerializerOptions{WriteIndented=true}));
File.WriteAllText(Path.Combine(root,"Compatibility/FrontendDocuments.json"),metadata.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"Generated {records.Count} compiled Razor views from existing derived documents. No database access.");
