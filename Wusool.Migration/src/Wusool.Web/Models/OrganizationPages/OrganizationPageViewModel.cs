namespace Wusool.Web.Models.OrganizationPages;

// Presentation context only. Membership and permissions are resolved on the server.
public sealed record OrganizationPageViewModel(string Route, string? UserId, string Email, bool AccountIntegrationEnabled, string ReturnDestination)
{
    public IReadOnlyDictionary<string,string> HtmlAttributes { get; init; } = new Dictionary<string,string>();
    public IReadOnlyDictionary<string,string> BodyAttributes { get; init; } = new Dictionary<string,string>();
    public bool ManagementLoginEnabled { get; init; }
    public string PortalRole { get; init; } = "Organization";
    public string IdentityJson => System.Text.Json.JsonSerializer.Serialize(new { id = UserId, email = Email, role = PortalRole });
}
