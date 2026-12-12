namespace Wusool.Application.Profiles;

public interface IAccountEmail
{
    bool IsConfigured { get; }
    Task SendResetAsync(string email,string userId,string token,CancellationToken ct);
    Task SendOrganizationSetupAsync(string email,string userId,string token,CancellationToken ct) =>
        Task.FromException(new NotSupportedException("This email provider does not support organization password setup."));
    Task SendAccountSetupAsync(string email,string userId,string token,CancellationToken ct) =>
        Task.FromException(new NotSupportedException("This email provider does not support account password setup."));
}
