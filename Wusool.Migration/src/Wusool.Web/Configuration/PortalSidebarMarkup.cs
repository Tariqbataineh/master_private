namespace Wusool.Web.Configuration;

public static class PortalSidebarMarkup
{
    private static readonly Lazy<string> Admin = new(() => Read("Wusool.AdminSidebar.html"));
    private static readonly Lazy<string> Organization = new(() => Read("Wusool.OrganizationSidebar.html"));

    public static string AdminSidebar => Admin.Value;
    public static string OrganizationSidebar => Organization.Value;

    private static string Read(string name)
    {
        using var stream = typeof(PortalSidebarMarkup).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing embedded sidebar {name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
