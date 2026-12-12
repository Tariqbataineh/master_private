namespace Wusool.Web.Models.PublicPages;
public sealed record PublicPageViewModel(string Route,bool AccountIntegrationEnabled,bool LoginPilotEnabled,bool RegistrationEnabled,string ReturnDestination)
{
 public IReadOnlyDictionary<string,string> HtmlAttributes {get;init;}=new Dictionary<string,string>();
 public IReadOnlyDictionary<string,string> BodyAttributes {get;init;}=new Dictionary<string,string>();
}
