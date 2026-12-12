namespace Wusool.Web.Models.UserPages;

// Presentation-only context. Business DTOs remain owned by Application services.
public sealed record UserPageViewModel(string Route, string UserId, string Email, bool AccountIntegrationEnabled)
{
    public IReadOnlyDictionary<string,string> HtmlAttributes { get; init; } = new Dictionary<string,string>();
    public IReadOnlyDictionary<string,string> BodyAttributes { get; init; } = new Dictionary<string,string>();
    public Guid SupportCommandId { get; init; } = Guid.NewGuid();
    public Guid? SupportBookingId { get; init; }
    public Guid? SupportReceiptId { get; init; }
    public string IdentityJson => System.Text.Json.JsonSerializer.Serialize(new { id = UserId, email = Email, role = "User" });
}
