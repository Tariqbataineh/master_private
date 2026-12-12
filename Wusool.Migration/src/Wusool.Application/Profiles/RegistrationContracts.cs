namespace Wusool.Application.Profiles;

public sealed record UserRegistrationInput(string Name,string Phone,string Email,string Password,string ConfirmPassword,bool Terms);
public interface IRegistrationEmail
{
    bool IsConfigured { get; }
    Task SendConfirmationAsync(string email,string userId,string token,CancellationToken ct);
}
public interface IUserRegistration
{
    Task RegisterAsync(UserRegistrationInput input,byte[] consentDocumentHash,CancellationToken ct);
    Task ConfirmAsync(string userId,string token,CancellationToken ct);
}
