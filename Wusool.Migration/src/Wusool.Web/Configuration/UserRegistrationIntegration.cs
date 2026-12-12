using System.Text.RegularExpressions;

namespace Wusool.Web.Configuration;

public sealed partial class UserRegistrationIntegration(IHostEnvironment environment,IConfiguration configuration)
{
    public bool Enabled { get; }=configuration.GetValue<bool>("UserRegistrationIntegration:Enabled")&&
        (environment.IsDevelopment()?true:throw new InvalidOperationException("User registration integration is permitted only in Development; production rollout is not configured."));
    [GeneratedRegex("<script\\b[^>]*src=\"([^\"]+)\"[^>]*>\\s*</script>")]
    private static partial Regex Scripts();
    public string Document(string html)
    {
        if(!Enabled)return html;
        var required=new[]{"../../assets/interaction-theme.js","../../assets/api-config.js","../../assets/interaction-policy.js","../../assets/service-registry.js","../../assets/http-client.js","../../assets/interaction-i18n.js","../../assets/interactions.js","../../assets/preferences.js","../../assets/site.js","../../assets/vendor/bootstrap-5.3.3/bootstrap.bundle.min.js"};
        if(Scripts().Matches(html).Count(m=>m.Groups[1].Value=="../js/register.js")!=1||Scripts().Matches(html).Count(m=>m.Groups[1].Value=="../../assets/page-runtime.js")!=1)throw new InvalidOperationException("Unexpected registration document scripts.");
        return Scripts().Replace(html,m=>m.Groups[1].Value switch{
            "../js/register.js"=>"<script src=\"/migration/registration/register.js\"></script>",
            "../../assets/page-runtime.js"=>"<script src=\"/migration/registration/boundary.js\"></script><script src=\"/migration/registration/page-runtime.js\"></script>",
            var path when required.Contains(path,StringComparer.Ordinal)=>m.Value,_=>""});
    }
}
