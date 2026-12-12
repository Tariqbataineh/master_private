using System.ComponentModel.DataAnnotations;

namespace Wusool.Web.Authentication;

public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MaxLength(1024)] string Password,
    [Required, RegularExpression("^(User|Organization|Admin)$")] string Role,
    [RegularExpression("^[0-9]{6}$")] string? AuthenticatorCode = null,
    [RegularExpression("^[0-9]{6}$")] string? EmailCode=null,
    [RegularExpression("^[a-f0-9]{32}$")] string? EmailChallengeId=null,
    bool ResendCode=false);

// Only fields backed by Identity. No invented approval, initial-setup,
// display-name, organization or membership values.
public sealed record AuthenticatedAccount(string Id, string Role, string? Email,
    string AuthenticationStatus = "authenticated");
