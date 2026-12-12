using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Wusool.Web.Authentication;

// Portal claims are derived from Identity and, for Organization, live membership.
// Arbitrary AspNetUserClaims role values must not add another portal privilege.
public sealed class ServerClaimsPrincipalFactory(UserManager<IdentityUser> users,
    IOptions<IdentityOptions> options, ServerAccountContext accounts)
    : UserClaimsPrincipalFactory<IdentityUser>(users, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(IdentityUser user)
    {
        var account = await accounts.ReadForPrincipalAsync(user)
            ?? throw new ServerAccountContextRejectedException();
        var identity = await base.GenerateClaimsAsync(user);
        foreach (var claim in identity.FindAll(Options.ClaimsIdentity.RoleClaimType).ToArray())
            identity.RemoveClaim(claim);
        foreach(var claim in identity.FindAll(BoundAccountSession.IdClaim).Concat(identity.FindAll(BoundAccountSession.HandleClaim)).ToArray()) identity.RemoveClaim(claim);
        // Authentication method is issued only by the verified MFA login path,
        // never inherited from editable/stored user claims.
        foreach(var claim in identity.FindAll("amr").ToArray())identity.RemoveClaim(claim);
        identity.AddClaim(new Claim(Options.ClaimsIdentity.RoleClaimType, account.Role));
        return identity;
    }
}

internal sealed class ServerAccountContextRejectedException() : Exception("An approved server account context is required.");
