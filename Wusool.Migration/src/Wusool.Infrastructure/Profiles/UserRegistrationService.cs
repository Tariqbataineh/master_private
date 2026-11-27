using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Domain.Communication;
using Wusool.Domain.Catalog;
using Wusool.Domain.Profiles;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Profiles;

public sealed partial class UserRegistrationService(WusoolDbContext db,UserManager<IdentityUser> users,RoleManager<IdentityRole> roles,IRegistrationEmail email,OrganizationLoginProvisioning provisioning,AdminUserInvitations invitations):IUserRegistration
{
    [GeneratedRegex(@"^07[0-9]{8}$",RegexOptions.CultureInvariant)]private static partial Regex Phone();
    private static ResourceFailure Invalid()=>new(400,"REGISTRATION_INVALID","Registration or confirmation could not be completed. Check the supplied information.");
    public async Task RegisterAsync(UserRegistrationInput input,byte[] consentDocumentHash,CancellationToken ct)
    {
        if(!email.IsConfigured)throw new ResourceFailure(503,"EMAIL_UNAVAILABLE","Verified email delivery is not configured; no registration was created.");
        var name=input.Name.Trim();var phone=input.Phone.Trim();var address=input.Email.Trim();
        if(name.Length is <3 or >80||!Phone().IsMatch(phone)||address.Length>254||!new EmailAddressAttribute().IsValid(address)||!input.Terms||
            input.Password.Length is <6 or >1024||!input.Password.Any(c=>c is >= 'A' and <= 'Z')||!input.Password.Any(c=>c is >= '0' and <= '9')||!input.Password.Any(c=>c is '@' or '_')||input.Password!=input.ConfirmPassword||consentDocumentHash.Length!=32)throw Invalid();
        if(!await roles.RoleExistsAsync("User"))throw new ResourceFailure(503,"REGISTRATION_UNAVAILABLE","The required server User role has not been provisioned. No default roles are seeded.");
        IdentityUser user;
        await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct))
        {
            // Reserve organization contact emails as well as Identity emails.
            // This includes legacy organizations without a linked representative,
            // and soft-deleted organizations to prevent accidental account takeover.
            var normalizedEmail=address.ToUpperInvariant();
            if(await db.Set<Organization>().AsNoTracking().AnyAsync(o=>o.ContactEmail!=null&&o.ContactEmail.ToUpper()==normalizedEmail,ct))throw Invalid();
            var existing=await users.FindByEmailAsync(address);
            if(existing is not null){
                var pending=await db.Set<UserRegistration>().AsNoTracking().SingleOrDefaultAsync(r=>r.UserId==existing.Id,ct);
                var profile=await db.UserProfiles.AsNoTracking().Where(p=>p.UserId==existing.Id).Select(p=>new{p.Name,p.ContactPhone}).SingleOrDefaultAsync(ct);
                if(pending is null||pending.ConfirmedAt is not null||existing.EmailConfirmed||!await users.CheckPasswordAsync(existing,input.Password)||(await users.GetRolesAsync(existing)).Count!=0||profile is null||profile.Name!=name||profile.ContactPhone!=phone||!System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(pending.ConsentDocumentHash,consentDocumentHash))throw Invalid();
                user=existing; // Exact pending retry, never update an existing account/profile.
            }
            else{
                user=new IdentityUser{UserName=address,Email=address,EmailConfirmed=false};
                if(!(await users.CreateAsync(user,input.Password)).Succeeded)throw Invalid();
                db.Add(new UserProfile{UserId=user.Id,Name=name,ContactPhone=phone,Version=Guid.NewGuid(),Career=new(){UserId=user.Id}});
                db.Add(new UserRegistration{UserId=user.Id,RequestedAt=DateTimeOffset.UtcNow,ConsentDocumentHash=consentDocumentHash.ToArray(),Version=Guid.NewGuid()});
                db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=user.Id,Action="request-user-registration",ResourceType="user-registration",ResourceId=user.Id,OccurredAt=DateTimeOffset.UtcNow});
                
                await db.SaveChangesAsync(ct);
            }
            await tx.CommitAsync(ct);
        }
        // Delivery happens after persistence. Failure leaves a role-less pending record,
        // never an active account; an exact retry can resend without duplicate creation.
        var token=await users.GenerateEmailConfirmationTokenAsync(user);
        await email.SendConfirmationAsync(address,user.Id,token,ct);
    }
    public async Task ConfirmAsync(string userId,string token,CancellationToken ct)
    {
        if(userId.Length is <1 or >450||token.Length is <1 or >4096)throw Invalid();
        if(!await roles.RoleExistsAsync("User"))throw new ResourceFailure(503,"REGISTRATION_UNAVAILABLE","The server User role is unavailable.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(await provisioning.TryConfirm(userId,token,ct)){await tx.CommitAsync(ct);await tx.DisposeAsync();await provisioning.SendPasswordSetup(userId,ct);return;}
        if(await invitations.TryConfirm(userId,token,ct)){await tx.CommitAsync(ct);await tx.DisposeAsync();await invitations.SendPasswordSetup(userId,ct);return;}
        var pending=await db.Set<UserRegistration>().SingleOrDefaultAsync(r=>r.UserId==userId,ct);
        var user=await users.FindByIdAsync(userId);
        if(pending is null||pending.ConfirmedAt is not null||user is null||user.EmailConfirmed||(await users.GetRolesAsync(user)).Count!=0)throw Invalid();
        if(!(await users.ConfirmEmailAsync(user,token)).Succeeded)throw Invalid();
        if(!(await users.AddToRoleAsync(user,"User")).Succeeded)throw new ResourceFailure(503,"REGISTRATION_UNAVAILABLE","Role assignment was not completed; confirmation was rolled back.");
        pending.ConfirmedAt=DateTimeOffset.UtcNow;pending.Version=Guid.NewGuid();
        db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=user.Id,Action="confirm-user-registration",ResourceType="user-registration",ResourceId=user.Id,OccurredAt=pending.ConfirmedAt.Value});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
}
