namespace Wusool.Web.Configuration;

// Maps an inventoried route source (e.g. "org/html/x.html") to its compiled Razor view. Route authorization remains on controllers.
public static class PortalViewPaths
{
    public static string Document(string source)
    {
        if(!System.Text.RegularExpressions.Regex.IsMatch(source,@"^(visitor|user|org|admin)/html/[a-z0-9-]+\.html$"))
            throw new ArgumentException("An inventoried source document is required.",nameof(source));
        var portal=source.Split('/')[0] switch {"visitor"=>"Public","user"=>"User","org"=>"Organization","admin"=>"Admin",_=>throw new ArgumentException(nameof(source))};
        return "Views/"+portal+"/"+Path.GetFileNameWithoutExtension(source)+".cshtml";
    }
}
