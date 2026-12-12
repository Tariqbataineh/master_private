using System.Text.Encodings.Web;
using System.Text.RegularExpressions;

namespace Wusool.Web.Configuration;

public sealed partial class ManagementLoginIntegration(IHostEnvironment environment,IConfiguration configuration)
{
    public bool Enabled { get; }=configuration.GetValue<bool>("ManagementLoginIntegration:Enabled")&&(environment.IsDevelopment()?true:throw new InvalidOperationException("Management login integration is permitted only in Development."));
    [GeneratedRegex("<script\\b[^>]*src=\"([^\"]+)\"[^>]*>\\s*</script>")]private static partial Regex Scripts();
    public string Document(string html,string role,string? returnTo)
    {
        if(!Enabled)return html;
        if(role is not("Admin" or "Organization"))throw new InvalidOperationException("Unsupported management portal.");
        var destination=Destination(role,returnTo);
        var allowed=new[]{"../../assets/interaction-theme.js","../../assets/api-config.js","../../assets/interaction-policy.js","../../assets/service-registry.js","../../assets/http-client.js","../../assets/interaction-i18n.js","../../assets/interactions.js","../../assets/preferences.js","../../assets/site.js","../../assets/vendor/bootstrap-5.3.3/bootstrap.bundle.min.js"};
        var result=Scripts().Replace(html,m=>m.Groups[1].Value switch{
            "../../assets/page-runtime.js"=>"<script src=\"/migration/management-login/boundary.js\"></script><script src=\"/migration/management-login/page-runtime.js\"></script>",
            "../js/admin-login.js" or "../js/organization-login.js"=>"<script src=\"/migration/management-login/login.js\"></script>",
            var name when allowed.Contains(name,StringComparer.Ordinal)=>m.Value,_=>""});
        return result.Replace("</head>",$"<meta name=\"wusool-management-role\" content=\"{role}\"><meta name=\"wusool-management-destination\" content=\"{HtmlEncoder.Default.Encode(destination)}\"></head>",StringComparison.Ordinal);
    }
    public static string Destination(string role,string? value)
    {
        var fallback=role=="Admin"?"/admin/html/admin-dashboard.html":"/org/html/branches.html";
        var approved=role=="Admin"?new[]{fallback,"/Admin/Dashboard","/admin/html/admin-organizations.html","/admin/html/admin-audit-log.html","/admin/html/account-data-review.html","/admin/html/admin-branches.html"}:new[]{fallback,"/org/html/subscription-plans.html","/org/html/add-branch.html","/org/html/edit-branch.html","/org/html/branch-working-hours.html"};
        if(string.IsNullOrEmpty(value)||value.Any(c=>char.IsControl(c)||c is '\\' or '#'))return fallback;
        var path=value.Split('?')[0];if(!approved.Contains(path,StringComparer.Ordinal))return fallback;
        for(var i=0;i<value.Length;i++)if(value[i]=='%'){if(i+2>=value.Length||!Uri.IsHexDigit(value[i+1])||!Uri.IsHexDigit(value[i+2]))return fallback;i+=2;}
        var decoded=Uri.UnescapeDataString(value);if(decoded.Any(c=>char.IsControl(c)||c is '\\' or '%' or '#')||decoded.Contains('\uFFFD'))return fallback;return value;
    }
}
