namespace Wusool.Web.Models.AdminPages;
public sealed record AdminPageViewModel(string Route,string? UserId,string Email,bool AccountIntegrationEnabled,string ReturnTo)
{
 public bool ManagementLoginEnabled{get;init;}
 public IReadOnlyDictionary<string,string> HtmlAttributes{get;init;}=new Dictionary<string,string>();
 public IReadOnlyDictionary<string,string> BodyAttributes{get;init;}=new Dictionary<string,string>();
}
