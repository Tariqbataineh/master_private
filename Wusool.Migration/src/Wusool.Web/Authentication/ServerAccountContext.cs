using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using Wusool.Application.Catalog;

namespace Wusool.Web.Authentication;

public sealed class ServerAccountContext(UserManager<IdentityUser> users,IServiceProvider services,IHttpContextAccessor http)
{
    private (string Id,string Role)? selected;
    // Existing frontend names, not new role privileges. Multiple roles and
    // Organization membership require an owner-approved context mapping.
    public static string? ResolveRole(IReadOnlyCollection<string> roles) =>
        roles.Count == 1 && roles.Single() is "User" or "Admin" ? roles.Single() : null;

    public static bool IdentityAllowsPortal(IReadOnlyCollection<string> roles,string portal) =>
        roles.Count==1 && (roles.Single() switch {
            "Admin" => portal=="Admin",
            "User" => portal is "User" or "Organization",
            "Organization" => portal=="Organization",
            _ => false
        });

    internal Task<AuthenticatedAccount?> ReadForPrincipalAsync(IdentityUser user) =>
        selected is { } account && account.Id == user.Id
            ? ReadAsync(user, account.Role)
            : Task.FromResult<AuthenticatedAccount?>(null);

    public async Task<AuthenticatedAccount?> ReadAsync(IdentityUser user,string? portal=null)
    {
        var cancellationToken = http.HttpContext?.RequestAborted ?? CancellationToken.None;
        try
        {
            return await ReadCoreAsync(user, portal, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Never establish an account context for a disconnected request.
            return null;
        }
    }

    private async Task<AuthenticatedAccount?> ReadCoreAsync(IdentityUser user, string? portal, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return null;
        if (users.SupportsUserLockout && await users.IsLockedOutAsync(user)) return null;
        if(!await services.GetRequiredService<IAccountSessionRegistry>().AccountAvailableAsync(user.Id,cancellationToken))return null;
        var roles=(await users.GetRolesAsync(user)).ToArray();
        if(roles.Length!=1)return null;
        var identityRole=ResolveRole(roles)??(roles[0]=="Organization"?"Organization":null);
        if(identityRole is null)return null;
        var principal=http.HttpContext?.User;
        var cookieRole=principal?.FindFirstValue(ClaimTypes.NameIdentifier)==user.Id?principal.FindFirstValue(ClaimTypes.Role):null;
        var role=portal??(selected?.Id==user.Id?selected.Value.Role:null)??cookieRole??identityRole;
        // Legacy organization representatives can still have the Identity role "User".
        // During /api/auth/me there is no explicit portal selection and the newly
        // issued Identity cookie can therefore carry "User", even though the login
        // endpoint selected the Organization context. Resolve the active membership
        // from server-owned SQL data before returning the authenticated account.
        if(portal is null && identityRole=="User")
        {
            MembershipContext? representative;
            try { representative=await services.GetRequiredService<IOrganizationAccess>()
                .ContextAsync(user.Id,cancellationToken); }
            catch(InvalidOperationException) { return null; }
            if(representative is not null && representative.OrganizationStatus=="active" && representative.ApprovalStatus=="approved")
                role="Organization";
        }
        // Portal selection chooses among server capabilities; it cannot assign a role.
        if(!IdentityAllowsPortal(roles,role))return null;
        // A legacy Identity "User" can own an approved organization. That user must
        // never obtain a User-portal session while representing an active organization.
        // Keep Organization-portal support for legacy representatives until a reviewed
        // account-role migration is performed. The membership is server-owned SQL data.
        if(role=="User" && identityRole=="User")
        {
            MembershipContext? membership;
            try { membership=await services.GetRequiredService<IOrganizationAccess>().ContextAsync(user.Id,cancellationToken); }
            catch(InvalidOperationException) { return null; }
            if(membership is not null && membership.OrganizationStatus=="active" && membership.ApprovalStatus=="approved")return null;
        }
        if(role=="Organization")
        {
            MembershipContext? context;
            try{context=await services.GetRequiredService<IOrganizationAccess>().ContextAsync(user.Id,cancellationToken);}
            catch(InvalidOperationException){return null;} // Unconfigured persistence fails closed.
            if(context is null||context.OrganizationStatus!="active"||context.ApprovalStatus!="approved")return null;
        }
        if (cancellationToken.IsCancellationRequested) return null;
        selected=(user.Id,role);
        return new(user.Id,role,user.Email);
    }
}
