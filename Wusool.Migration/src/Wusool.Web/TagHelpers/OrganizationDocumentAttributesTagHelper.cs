using Microsoft.AspNetCore.Razor.TagHelpers;
namespace Wusool.Web.TagHelpers;

[HtmlTargetElement("html",Attributes="organization-page-attributes")]
[HtmlTargetElement("body",Attributes="organization-page-attributes")]
public sealed class OrganizationDocumentAttributesTagHelper : TagHelper
{
    public IReadOnlyDictionary<string,string> OrganizationPageAttributes {get;set;} = new Dictionary<string,string>();
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.RemoveAll("organization-page-attributes");
        var allowed=output.TagName=="html"?new[]{"lang","dir"}:new[]{"class","data-page","data-wu-portal-dashboard","data-wu-recruitment"};
        foreach(var (name,value) in OrganizationPageAttributes)
        {
            if(!allowed.Contains(name,StringComparer.Ordinal))throw new InvalidOperationException("Unsupported document presentation attribute.");
            output.Attributes.SetAttribute(name,value);
        }
    }
}
