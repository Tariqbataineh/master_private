namespace Wusool.Domain.Profiles;

// A pending registration never owns an application role before email confirmation.
public sealed class UserRegistration
{
    public string UserId { get; set; } = "";
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public byte[] ConsentDocumentHash { get; set; } = [];
    public Guid Version { get; set; }
}
