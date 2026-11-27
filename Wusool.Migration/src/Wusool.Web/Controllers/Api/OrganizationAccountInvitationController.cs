using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Communication;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Profiles;

namespace Wusool.Web.Controllers.Api;

// SQL-backed invitations: a pending invitation never grants organization access.
// Representative reassignment occurs only after the recipient proves mailbox ownership
// and chooses a private password, in one serializable SQL transaction.
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrganizationAccountInvitationController(
    WusoolDbContext db,
    UserManager<IdentityUser> users,
    SignInManager<IdentityUser> signIns,
    RoleManager<IdentityRole> roles,
    ISmtpEmailTransport smtp,
    IConfiguration configuration) : ControllerBase
{
    private const string Channel = "organization-representative-invitation-v2";
    private static readonly TimeSpan ValidFor = TimeSpan.FromHours(24);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(2);
    public sealed record InviteInput([Required, MaxLength(1024)] string CurrentPassword, [MaxLength(500)] string? NewEmail);
    public sealed record ActivateInput(Guid OrganizationId, [Required] string UserId,
        [Required] string Token, [Required] string Nonce,
        [Required] string Password, [Required] string ConfirmPassword);
    private static IActionResult Error(int status, string code, string message) =>
        new ObjectResult(new { code, message }) { StatusCode = status };
    private static Guid Key(Guid id)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Channel + "|" + id.ToString("D")));
        return new Guid(hash.AsSpan(0, 16));
    }
    private static byte[] Hash(string nonce) => SHA256.HashData(Encoding.UTF8.GetBytes(nonce));
    private void Audit(string actor, string action, Guid id, string reason) => db.Add(new AuditEvent
    {
        Id = Guid.NewGuid(), ActorId = actor, Action = action, ResourceType = "organization",
        ResourceId = id.ToString("D"), Reason = reason, OccurredAt = DateTimeOffset.UtcNow
    });
    private static bool ValidAddress(string? email) => OrganizationLoginProvisioning.Deliverable(email);
    private static bool ValidPassword(string p) => p.Length is >= 6 and <= 1024 &&
        p.Any(char.IsUpper) && p.Any(char.IsDigit) && p.Any(c => c is '@' or '_');

    [Authorize(Roles = "Admin")]
    [HttpPost("/api/admin/organizations/{id:guid}/send-account-invitation")]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> Send(Guid id, [FromBody] InviteInput input, CancellationToken ct)
    {
        if (!smtp.IsConfigured || !EmailPublicOrigin.Valid(configuration))
            return Error(503, "EMAIL_UNAVAILABLE", "SMTP and HTTPS public origin are required.");
        var admin = await users.GetUserAsync(User);
        if (admin is null || !await users.IsInRoleAsync(admin, "Admin")) return Forbid();
        if (!(await signIns.CheckPasswordSignInAsync(admin, input.CurrentPassword, true)).Succeeded)
            return Error(403, "ADMIN_PASSWORD_INVALID", "Admin password confirmation failed.");
        if (!await roles.RoleExistsAsync("Organization"))
            return Error(503, "ORGANIZATION_ROLE_MISSING", "Organization Identity role is unavailable.");

        var now = DateTimeOffset.UtcNow;
        IdentityUser recipient;
        string address;
        string? oldId;
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            var org = await db.Set<Organization>().SingleOrDefaultAsync(o => o.Id == id, ct);
            if (org is null) return NotFound();
            if (org.IsDeleted || org.Status != "active" || org.ApprovalStatus != "approved")
                return Error(409, "ORGANIZATION_NOT_APPROVED", "Approve the organization first.");

            oldId = org.RepresentativeUserId;
            IdentityUser? old = oldId is null ? null : await users.FindByIdAsync(oldId);
            var activated = old is not null && old.EmailConfirmed && await users.HasPasswordAsync(old) &&
                await db.Set<OrganizationMembership>().AnyAsync(m => m.OrganizationId == id && m.UserId == old.Id && m.Active, ct);
            address = (input.NewEmail ?? (activated ? old!.Email : org.ContactEmail))?.Trim() ?? "";
            if (!ValidAddress(address)) return Error(400, "EMAIL_INVALID", "Supply a deliverable representative email.");
            if (await users.IsInRoleAsync(admin, "Organization"))
                return Error(409, "ADMIN_ROLE_CONFLICT", "Administrator account has ambiguous roles.");

            if (activated && string.Equals(address, old!.Email, StringComparison.OrdinalIgnoreCase))
                return Error(409, "ALREADY_ACTIVE", "This representative is already active. Enter a different email to transfer access; existing representatives can use password recovery.");
            if (!activated && old is not null && (old.EmailConfirmed || await users.HasPasswordAsync(old) ||
                (await users.GetRolesAsync(old)).Count != 0))
                return Error(409, "REPRESENTATIVE_CONFLICT", "Existing representative is not an eligible pending account.");

            // An email cannot be reallocated from an existing Identity account, nor from another organization.
            if (await db.Set<Organization>().AnyAsync(o => o.Id != id && o.ContactEmail != null && o.ContactEmail.ToUpper() == address.ToUpper(), ct))
                return Error(409, "EMAIL_CONFLICT", "Another organization uses this email.");
            var invitation = await db.DeliveryOutbox.SingleOrDefaultAsync(x => x.Id == Key(id) && x.Channel == Channel, ct);
            if (invitation is not null && invitation.SentAt is not null && now - invitation.SentAt < ResendCooldown)
                return Error(429, "RESEND_COOLDOWN", "Wait two minutes before resending.");
            if (invitation is not null && invitation.Attempts >= 30)
                return Error(429, "INVITATION_LIMIT", "Invitation attempt limit reached; contact an administrator.");

            var existing = await users.FindByEmailAsync(address);
            // Only an existing pending reservation for THIS organization may be reused.
            if (existing is not null && (
                (invitation?.RecipientUserId != existing.Id && oldId != existing.Id) ||
                existing.EmailConfirmed || await users.HasPasswordAsync(existing) ||
                (await users.GetRolesAsync(existing)).Count != 0 ||
                await db.Set<OrganizationMembership>().AnyAsync(m => m.UserId == existing.Id && m.Active, ct)))
                return Error(409, "EMAIL_ALREADY_IN_USE", "Email belongs to another account.");

            if (existing is null)
            {
                recipient = new IdentityUser { Email = address, UserName = address, EmailConfirmed = false };
                if (!(await users.CreateAsync(recipient)).Succeeded)
                    return Error(409, "IDENTITY_CREATE_FAILED", "Could not reserve the email.");
            }
            else recipient = existing;

            if (invitation is null)
            {
                invitation = new DeliveryOutbox { Id = Key(id), Channel = Channel, CreatedAt = now };
                db.DeliveryOutbox.Add(invitation);
            }
            // Rotate the security stamp, invalidating earlier email confirmation tokens.
            if (!(await users.UpdateSecurityStampAsync(recipient)).Succeeded)
                return Error(409, "INVITATION_ROTATION_FAILED", "Could not invalidate previous tokens.");
            invitation.RecipientUserId = recipient.Id;
            invitation.Destination = address;
            invitation.ProtectedPayload = Hash(nonce); // only token hash; no plaintext token retained
            invitation.State = "prepared";
            invitation.NextAttemptAt = now.Add(ValidFor); // invitation expiration
            invitation.SentAt = null;
            invitation.Attempts++;
            invitation.UpdatedAt = now;
            invitation.Version = Guid.NewGuid();
            // Never change org.RepresentativeUserId or ContactEmail before activation.
            Audit(admin.Id, activated ? "invite-representative-transfer" : "invite-representative-activation", id,
                "Invitation prepared for " + address + "; no representative access changed.");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var token = await users.GenerateEmailConfirmationTokenAsync(recipient);
        var proof = Uri.EscapeDataString(JsonSerializer.Serialize(new
        {
            organizationId = id, userId = recipient.Id, token, nonce
        }));
        var link = new Uri(new Uri(configuration["RegistrationEmail:PublicOrigin"]!),
            "org/activate-account.html").AbsoluteUri + "#invite=" + proof;
        using var mail = new MailMessage(configuration["RegistrationEmail:From"]!, address,
            "Wusool organization account invitation / دعوة حساب المؤسسة",
            "Confirm your email and choose a password to access this organization. " +
            "Your access will not be transferred until you complete activation.\n\n" + link);
        mail.SubjectEncoding = Encoding.UTF8;
        mail.BodyEncoding = Encoding.UTF8;
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
            "<!doctype html><html><body><p>Confirm your email and set a private password for your organization account:</p><p><a href=\"" +
            WebUtility.HtmlEncode(link) + "\">Activate account</a></p></body></html>", Encoding.UTF8, "text/html"));
        try { await smtp.SendAsync(mail, ct); }
        catch (Exception ex) when (ex is Wusool.Application.Catalog.ResourceFailure or SmtpException or OperationCanceledException)
        {
            var failed = await db.DeliveryOutbox.SingleOrDefaultAsync(x => x.Id == Key(id) && x.Channel == Channel, CancellationToken.None);
            if (failed is not null && CryptographicOperations.FixedTimeEquals(failed.ProtectedPayload, Hash(nonce)))
            {
                failed.State = "smtp-unconfirmed"; failed.LastErrorCode = "SMTP_UNCONFIRMED";
                failed.UpdatedAt = DateTimeOffset.UtcNow; failed.Version = Guid.NewGuid();
                await db.SaveChangesAsync(CancellationToken.None);
            }
            return Error(503, "INVITATION_NOT_CONFIRMED", "SMTP acceptance was not confirmed. You may resend after the cooldown.");
        }
        var sent = await db.DeliveryOutbox.SingleOrDefaultAsync(x => x.Id == Key(id) && x.Channel == Channel, CancellationToken.None);
        if (sent is not null && CryptographicOperations.FixedTimeEquals(sent.ProtectedPayload, Hash(nonce)))
        {
            sent.State = "smtp-accepted"; sent.SentAt = DateTimeOffset.UtcNow;
            sent.LastErrorCode = null; sent.UpdatedAt = DateTimeOffset.UtcNow; sent.Version = Guid.NewGuid();
            await db.SaveChangesAsync(CancellationToken.None);
        }
        return Accepted(new { state = "smtp-accepted", message = "SMTP accepted the invitation; mailbox delivery is not guaranteed." });
    }

    [AllowAnonymous]
    [EnableRateLimiting("user-registration")]
    [HttpPost("/api/auth/activate-organization-account")]
    [RequestSizeLimit(16384)]
    public async Task<IActionResult> Activate([FromBody] ActivateInput input, CancellationToken ct)
    {
        if (input.OrganizationId == Guid.Empty || string.IsNullOrEmpty(input.UserId) ||
            input.Password != input.ConfirmPassword || !ValidPassword(input.Password) ||
            string.IsNullOrEmpty(input.Token) || string.IsNullOrEmpty(input.Nonce))
            return Error(400, "VALIDATION_ERROR", "Invalid activation request.");
        var now = DateTimeOffset.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var org = await db.Set<Organization>().SingleOrDefaultAsync(o => o.Id == input.OrganizationId, ct);
        var row = await db.DeliveryOutbox.SingleOrDefaultAsync(x => x.Id == Key(input.OrganizationId) && x.Channel == Channel, ct);
        var user = await users.FindByIdAsync(input.UserId);
        if (org is null || row is null || user is null || org.IsDeleted || org.Status != "active" ||
            org.ApprovalStatus != "approved" || row.State is not ("smtp-accepted" or "smtp-unconfirmed") ||
            row.RecipientUserId != user.Id || row.NextAttemptAt <= now ||
            !string.Equals(row.Destination, user.Email, StringComparison.OrdinalIgnoreCase) ||
            user.EmailConfirmed || await users.HasPasswordAsync(user) ||
            (await users.GetRolesAsync(user)).Count != 0 ||
            await db.Set<OrganizationMembership>().AnyAsync(m => m.UserId == user.Id && m.Active, ct))
            return Error(400, "INVITATION_INVALID", "Invitation is invalid, expired or already used.");
        var expected = Hash(input.Nonce);
        if (row.ProtectedPayload.Length != expected.Length ||
            !CryptographicOperations.FixedTimeEquals(row.ProtectedPayload, expected))
            return Error(400, "INVITATION_REPLACED", "A newer invitation was issued.");
        if (!(await users.ConfirmEmailAsync(user, input.Token)).Succeeded)
            return Error(400, "INVITATION_EXPIRED", "Email confirmation token is invalid or expired.");
        if (!(await users.AddPasswordAsync(user, input.Password)).Succeeded)
            return Error(400, "PASSWORD_REJECTED", "Password does not satisfy Identity policy.");
        if (!(await users.AddToRoleAsync(user, "Organization")).Succeeded)
            return Error(409, "ROLE_ASSIGNMENT_FAILED", "Organization role could not be assigned.");

        var oldId = org.RepresentativeUserId;
        if (oldId is not null && oldId != user.Id)
        {
            var old = await users.FindByIdAsync(oldId);
            if (old is null) return Error(409, "OLD_REPRESENTATIVE_MISSING", "Previous representative needs administrative review.");
            var oldMemberships = await db.Set<OrganizationMembership>()
                .Where(m => m.OrganizationId == org.Id && m.UserId == oldId && m.Active).ToListAsync(ct);
            // Transfer only if the old account was genuinely active, or an untouched pending reservation.
            if (oldMemberships.Count == 0 && (old.EmailConfirmed || await users.HasPasswordAsync(old)))
                return Error(409, "REPRESENTATIVE_STATE_CONFLICT", "Prior representative state changed.");
            foreach (var membership in oldMemberships)
            {
                membership.Active = false; membership.Version = Guid.NewGuid();
            }
            if (oldMemberships.Count != 0 && !(await users.UpdateSecurityStampAsync(old)).Succeeded)
                return Error(409, "SESSION_REVOCATION_FAILED", "Could not revoke old representative sessions.");
        }
        var member = await db.Set<OrganizationMembership>()
            .SingleOrDefaultAsync(m => m.OrganizationId == org.Id && m.UserId == user.Id, ct);
        if (member is null)
        {
            member = new OrganizationMembership { Id = Guid.NewGuid(), OrganizationId = org.Id, UserId = user.Id };
            db.Add(member);
        }
        member.MembershipRole = "owner"; member.Active = true; member.AllBranches = true;
        member.Version = Guid.NewGuid();
        org.RepresentativeUserId = user.Id;
        org.ContactEmail = user.Email;
        org.Version = Guid.NewGuid();
        row.State = "activated"; row.ProtectedPayload = []; row.NextAttemptAt = null;
        row.Version = Guid.NewGuid(); row.UpdatedAt = now;
        Audit(user.Id, oldId is null ? "activate-organization-representative" : "transfer-organization-representative",
            org.Id, "Email verified; organization representative switched without deleting organization data.");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(new { state = "activated", next = "/org/html/organization-login.html" });
    }
}
