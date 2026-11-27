using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Profiles;
using Wusool.Domain.Schema.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Profiles;

/// <summary>
/// Admin-created visitor (User) accounts. The admin never chooses or sees a password and
/// no access exists until the recipient proves mailbox ownership, sets a private password
/// and accepts the account terms. Only then is the User role granted.
/// States: confirmation-smtp-accepted | confirmation-unconfirmed → email-confirmed-awaiting-password
/// → password-setup-smtp-accepted → activated.
/// </summary>
public sealed partial class AdminUserInvitations(WusoolDbContext db, UserManager<IdentityUser> users, RoleManager<IdentityRole> roles,
    IRegistrationEmail email, IAccountEmail recovery, IHostEnvironment environment)
{
    public const string Channel = "admin-user-invitation-v1";
    [GeneratedRegex(@"^07[0-9]{8}$", RegexOptions.CultureInvariant)] private static partial Regex Phone();
    private static ResourceFailure Invalid(string message) => new(400, "USER_INVITATION_INVALID", message);

    public sealed record InviteResult(string UserId, string Email, bool EmailSent);

    public async Task<InviteResult> Invite(string actor, string name, string address, string phone, string? city, string reason, CancellationToken ct)
    {
        name = name.Trim(); address = address.Trim(); phone = phone.Trim(); city = string.IsNullOrWhiteSpace(city) ? null : city.Trim(); reason = reason.Trim();
        if (name.Length is < 3 or > 80) throw Invalid("Full name must be 3–80 characters.");
        if (address.Length > 254 || !new EmailAddressAttribute().IsValid(address) || !SmtpEmailTransport.Mailbox(address)) throw Invalid("A valid email address is required.");
        if (!Phone().IsMatch(phone)) throw Invalid("Phone must be a Jordanian mobile number like 07XXXXXXXX.");
        if (city?.Length > 80) throw Invalid("City must be at most 80 characters.");
        if (reason.Length is < 3 or > 2000) throw Invalid("A reason is required for the audit log.");
        if (!email.IsConfigured) throw new ResourceFailure(503, "EMAIL_UNAVAILABLE", "Verified email delivery is not configured; no account was created.");
        if (!await roles.RoleExistsAsync("User")) throw new ResourceFailure(503, "REGISTRATION_UNAVAILABLE", "The server User role is unavailable.");

        IdentityUser user;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            var normalized = address.ToUpperInvariant();
            // Same reservation rules as self-registration: never reuse an identity or an organization contact address.
            if (await users.FindByEmailAsync(address) is not null)
                throw new ResourceFailure(409, "ACCOUNT_EXISTS", "An account with this email already exists.");
            if (await db.Set<Organization>().AsNoTracking().AnyAsync(o => o.ContactEmail != null && o.ContactEmail.ToUpper() == normalized, ct))
                throw new ResourceFailure(409, "ACCOUNT_EXISTS", "This email is reserved by an organization.");
            user = new IdentityUser { UserName = address, Email = address, EmailConfirmed = false };
            if (!(await users.CreateAsync(user)).Succeeded) throw Invalid("The account could not be created.");
            db.Add(new UserProfile { UserId = user.Id, Name = name, ContactPhone = phone, Version = Guid.NewGuid(), Career = new() { UserId = user.Id, City = city } });
            var now = DateTimeOffset.UtcNow;
            db.DeliveryOutbox.Add(new DeliveryOutbox { Id = Guid.NewGuid(), RecipientUserId = user.Id, Channel = Channel, Destination = address, State = "confirmation-queued", CreatedAt = now, UpdatedAt = now });
            db.Add(new AuditEvent { Id = Guid.NewGuid(), ActorId = actor, Action = "invite-user-account", ResourceType = "identity-account", ResourceId = user.Id, Reason = reason, OccurredAt = now });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        // Delivery after persistence; the pending account has no role and no password either way.
        var row = await db.DeliveryOutbox.SingleAsync(x => x.Channel == Channel && x.RecipientUserId == user.Id, ct);
        var sent = false;
        try { await email.SendConfirmationAsync(address, user.Id, await users.GenerateEmailConfirmationTokenAsync(user), ct); sent = true; }
        catch (ResourceFailure) { /* Reported to the admin; never auto-retried. */ }
        row.State = sent ? "confirmation-smtp-accepted" : "confirmation-unconfirmed";
        row.SentAt = sent ? DateTimeOffset.UtcNow : null; row.Attempts++; row.LastErrorCode = sent ? null : "SMTP_UNCONFIRMED"; row.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(CancellationToken.None);
        return new InviteResult(user.Id, address, sent);
    }

    /// <summary>Called inside the email-confirmation transaction. Returns false when the user was not admin-invited.</summary>
    public async Task<bool> TryConfirm(string userId, string token, CancellationToken ct)
    {
        var row = await db.DeliveryOutbox.SingleOrDefaultAsync(x => x.Channel == Channel && x.RecipientUserId == userId &&
            (x.State == "confirmation-smtp-accepted" || x.State == "confirmation-unconfirmed"), ct);
        if (row is null) return false;
        var user = await users.FindByIdAsync(userId) ?? throw Invalid("Account unavailable.");
        if (user.Email != row.Destination || (await users.GetRolesAsync(user)).Count != 0) throw Invalid("Invitation requires review.");
        if (!(await users.ConfirmEmailAsync(user, token)).Succeeded) throw new ResourceFailure(400, "INVALID_CONFIRMATION", "Email confirmation is invalid or expired.");
        row.State = "email-confirmed-awaiting-password"; row.UpdatedAt = DateTimeOffset.UtcNow;
        db.Add(new AuditEvent { Id = Guid.NewGuid(), ActorId = user.Id, Action = "confirm-user-invitation", ResourceType = "identity-account", ResourceId = user.Id, OccurredAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Sends the private password setup link once the mailbox is verified.</summary>
    public async Task SendPasswordSetup(string userId, CancellationToken ct)
    {
        var row = await db.DeliveryOutbox.SingleOrDefaultAsync(x => x.Channel == Channel && x.RecipientUserId == userId && x.State == "email-confirmed-awaiting-password", ct);
        if (row is null) return;
        var user = await users.FindByIdAsync(userId) ?? throw Invalid("Account unavailable.");
        try
        {
            await recovery.SendAccountSetupAsync(user.Email!, user.Id, await users.GeneratePasswordResetTokenAsync(user), ct);
            row.State = "password-setup-smtp-accepted"; row.SentAt = DateTimeOffset.UtcNow; row.LastErrorCode = null;
        }
        catch (ResourceFailure) { row.LastErrorCode = "PASSWORD_SETUP_UNCONFIRMED"; }
        row.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Inside the password-reset transaction: grant the User role only with accepted terms.</summary>
    public async Task CompleteAfterPasswordReset(string userId, bool terms, CancellationToken ct)
    {
        var row = await db.DeliveryOutbox.SingleOrDefaultAsync(x => x.Channel == Channel && x.RecipientUserId == userId &&
            (x.State == "email-confirmed-awaiting-password" || x.State == "password-setup-smtp-accepted"), ct);
        if (row is null) return;
        if (!terms) throw new ResourceFailure(400, "TERMS_REQUIRED", "Accept the account terms before activating the account.");
        var user = await users.FindByIdAsync(userId) ?? throw Invalid("Account unavailable.");
        if (!user.EmailConfirmed || !await users.HasPasswordAsync(user)) throw Invalid("Verify the email and set a private password first.");
        if ((await users.GetRolesAsync(user)).Count != 0) throw Invalid("Account already has a role.");
        var now = DateTimeOffset.UtcNow;
        var consent = await db.Set<UserRegistration>().SingleOrDefaultAsync(x => x.UserId == user.Id, ct);
        if (consent is null)
        {
            var hash = System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine(environment.ContentRootPath, "Views/Public/register.cshtml"), ct));
            consent = new UserRegistration { UserId = user.Id, RequestedAt = row.CreatedAt, ConsentDocumentHash = hash, Version = Guid.NewGuid() };
            db.Add(consent);
        }
        consent.ConfirmedAt ??= now; consent.Version = Guid.NewGuid();
        if (!(await users.AddToRoleAsync(user, "User")).Succeeded) throw new ResourceFailure(503, "REGISTRATION_UNAVAILABLE", "Role assignment was not completed.");
        row.State = "activated"; row.UpdatedAt = now;
        db.Add(new AuditEvent { Id = Guid.NewGuid(), ActorId = user.Id, Action = "activate-invited-user-account", ResourceType = "identity-account", ResourceId = user.Id, OccurredAt = now });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Invitation state for the admin list, so pending accounts are labelled honestly.</summary>
    public Task<Dictionary<string, string>> States(IEnumerable<string> userIds, CancellationToken ct)
    {
        var ids = userIds.ToList();
        return db.DeliveryOutbox.AsNoTracking().Where(x => x.Channel == Channel && x.RecipientUserId != null && ids.Contains(x.RecipientUserId))
            .ToDictionaryAsync(x => x.RecipientUserId!, x => x.State, ct);
    }
}
