namespace Wusool.Web.Configuration;
public sealed record PortalComponent(Guid Id,string Route,string Language,string Name,string Kind,string Content,string? Href,Guid? MediaAssetId=null);
public sealed record PortalComponentLibrary(IReadOnlyList<PortalComponent> Items);
