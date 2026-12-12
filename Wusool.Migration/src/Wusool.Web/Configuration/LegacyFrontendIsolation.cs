using System.Text.RegularExpressions;

namespace Wusool.Web.Configuration;

// Response-only compatibility: existing SQL/Identity adapters are never altered.
public static partial class LegacyFrontendIsolation
{
    [GeneratedRegex("<script\\b[^>]*src=\"([^\"]+)\"[^>]*>\\s*</script>")]
    private static partial Regex Scripts();
    private static readonly HashSet<string> BusinessRuntimes=new(StringComparer.Ordinal){"platform-runtime.js","public-data-bridge.js","dynamic-form-runtime.js","behavior-runtime.js","error-runtime.js","maintenance-runtime.js","catalog-runtime.js","feature-store.js","behavior-service.js","external-screens.js"};
    public static string Document(string html)
    {
        var result=Scripts().Replace(html,m=>{
            var name=m.Groups[1].Value;var file=name.Split('/')[^1];
            if(BusinessRuntimes.Contains(file))return "";
            if(file=="live-sync.js")return "<script src=\"/migration/frontend/legacy-live.js\"></script>";
            if(name=="../js/home.js")return "<script src=\"/migration/frontend/legacy-home.js\"></script>";
            return m.Value;
        });
        return result.Replace("<head>","<head><script src=\"/migration/frontend/boundary.js\"></script>",StringComparison.Ordinal).Replace("</body>","<script src=\"/migration/frontend/legacy-status.js\"></script></body>",StringComparison.Ordinal);
    }
}
