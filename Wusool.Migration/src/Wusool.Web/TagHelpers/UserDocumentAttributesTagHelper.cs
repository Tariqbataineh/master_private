using Microsoft.AspNetCore.Razor.TagHelpers;
namespace Wusool.Web.TagHelpers;

[HtmlTargetElement("html",Attributes="user-page-attributes")]
[HtmlTargetElement("body",Attributes="user-page-attributes")]
public sealed class UserDocumentAttributesTagHelper : TagHelper
{
    public IReadOnlyDictionary<string,string> UserPageAttributes {get;set;} = new Dictionary<string,string>();
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.RemoveAll("user-page-attributes");
        var allowed=output.TagName=="html"?new[]{"lang","dir"}:new[]{"class","data-page","data-wu-portal-dashboard"};
        foreach(var (name,value) in UserPageAttributes)
        {
            if(!allowed.Contains(name,StringComparer.Ordinal))throw new InvalidOperationException("Unsupported document presentation attribute.");
            output.Attributes.SetAttribute(name,value);
        }
    }
}
