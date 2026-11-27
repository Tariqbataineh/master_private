using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Wusool.Tests;

// Test assembly only. Never registered by the Web/Infrastructure projects.
// Exercises real UserManager, password hashing, SignInManager and cookie handlers;
// does not emulate SQL Server constraints, transactions or EF persistence.
public sealed class EphemeralIdentityStore : IUserPasswordStore<IdentityUser>,
    IUserEmailStore<IdentityUser>, IUserRoleStore<IdentityUser>,
    IUserSecurityStampStore<IdentityUser>, IUserLockoutStore<IdentityUser>,
    IUserTwoFactorStore<IdentityUser>, IUserPhoneNumberStore<IdentityUser>,
    IUserAuthenticatorKeyStore<IdentityUser>, IUserClaimStore<IdentityUser>, IRoleStore<IdentityRole>
{
    private readonly ConcurrentDictionary<string, IdentityUser> users = new();
    private readonly ConcurrentDictionary<string, IdentityRole> roles = new();
    private readonly ConcurrentDictionary<string, List<string>> assignments = new();
    private readonly ConcurrentDictionary<string, List<Claim>> claims = new();
    private readonly ConcurrentDictionary<string, string> authenticatorKeys = new();
    public void Dispose() { }
    public Task<string> GetUserIdAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.Id);
    public Task<string?> GetUserNameAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.UserName);
    public Task SetUserNameAsync(IdentityUser u, string? value, CancellationToken c) { u.UserName = value; return Task.CompletedTask; }
    public Task<string?> GetNormalizedUserNameAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.NormalizedUserName);
    public Task SetNormalizedUserNameAsync(IdentityUser u, string? value, CancellationToken c) { u.NormalizedUserName = value; return Task.CompletedTask; }
    public Task<IdentityResult> CreateAsync(IdentityUser u, CancellationToken c) { users[u.Id] = u; return Task.FromResult(IdentityResult.Success); }
    public Task<IdentityResult> UpdateAsync(IdentityUser u, CancellationToken c) { users[u.Id] = u; return Task.FromResult(IdentityResult.Success); }
    public Task<IdentityResult> DeleteAsync(IdentityUser u, CancellationToken c) { users.TryRemove(u.Id, out _); return Task.FromResult(IdentityResult.Success); }
    public Task<IdentityUser?> FindByIdAsync(string id, CancellationToken c) => Task.FromResult(users.GetValueOrDefault(id));
    public Task<IdentityUser?> FindByNameAsync(string name, CancellationToken c) => Task.FromResult(users.Values.SingleOrDefault(u => u.NormalizedUserName == name));
    public Task SetPasswordHashAsync(IdentityUser u, string? hash, CancellationToken c) { u.PasswordHash = hash; return Task.CompletedTask; }
    public Task<string?> GetPasswordHashAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.PasswordHash);
    public Task<bool> HasPasswordAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.PasswordHash is not null);
    public Task SetEmailAsync(IdentityUser u, string? value, CancellationToken c) { u.Email = value; return Task.CompletedTask; }
    public Task<string?> GetEmailAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.Email);
    public Task<bool> GetEmailConfirmedAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.EmailConfirmed);
    public Task SetEmailConfirmedAsync(IdentityUser u, bool value, CancellationToken c) { u.EmailConfirmed = value; return Task.CompletedTask; }
    public Task<IdentityUser?> FindByEmailAsync(string email, CancellationToken c) => Task.FromResult(users.Values.SingleOrDefault(u => u.NormalizedEmail == email));
    public Task<string?> GetNormalizedEmailAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.NormalizedEmail);
    public Task SetNormalizedEmailAsync(IdentityUser u, string? value, CancellationToken c) { u.NormalizedEmail = value; return Task.CompletedTask; }
    public Task AddToRoleAsync(IdentityUser u, string role, CancellationToken c) { assignments.GetOrAdd(u.Id, _ => []).Add(role); return Task.CompletedTask; }
    public Task RemoveFromRoleAsync(IdentityUser u, string role, CancellationToken c) { assignments.GetOrAdd(u.Id, _ => []).Remove(role); return Task.CompletedTask; }
    public Task<IList<string>> GetRolesAsync(IdentityUser u, CancellationToken c) => Task.FromResult<IList<string>>(assignments.GetOrAdd(u.Id, _ => []).Select(n => roles.Values.Single(r => r.NormalizedName == n).Name!).ToList());
    public Task<bool> IsInRoleAsync(IdentityUser u, string role, CancellationToken c) => Task.FromResult(assignments.GetOrAdd(u.Id, _ => []).Contains(role));
    public Task<IList<IdentityUser>> GetUsersInRoleAsync(string role, CancellationToken c) => Task.FromResult<IList<IdentityUser>>(users.Values.Where(u => assignments.GetOrAdd(u.Id, _ => []).Contains(role)).ToList());
    public Task SetSecurityStampAsync(IdentityUser u, string stamp, CancellationToken c) { u.SecurityStamp = stamp; return Task.CompletedTask; }
    public Task<string?> GetSecurityStampAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.SecurityStamp);
    public Task<DateTimeOffset?> GetLockoutEndDateAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.LockoutEnd);
    public Task SetLockoutEndDateAsync(IdentityUser u, DateTimeOffset? value, CancellationToken c) { u.LockoutEnd = value; return Task.CompletedTask; }
    public Task<int> IncrementAccessFailedCountAsync(IdentityUser u, CancellationToken c) => Task.FromResult(++u.AccessFailedCount);
    public Task ResetAccessFailedCountAsync(IdentityUser u, CancellationToken c) { u.AccessFailedCount = 0; return Task.CompletedTask; }
    public Task<int> GetAccessFailedCountAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.AccessFailedCount);
    public Task<bool> GetLockoutEnabledAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.LockoutEnabled);
    public Task SetLockoutEnabledAsync(IdentityUser u, bool value, CancellationToken c) { u.LockoutEnabled = value; return Task.CompletedTask; }
    public Task SetTwoFactorEnabledAsync(IdentityUser u, bool value, CancellationToken c) { u.TwoFactorEnabled = value; return Task.CompletedTask; }
    public Task<bool> GetTwoFactorEnabledAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.TwoFactorEnabled);
    public Task SetPhoneNumberAsync(IdentityUser u, string? value, CancellationToken c) { u.PhoneNumber = value; return Task.CompletedTask; }
    public Task<string?> GetPhoneNumberAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.PhoneNumber);
    public Task<bool> GetPhoneNumberConfirmedAsync(IdentityUser u, CancellationToken c) => Task.FromResult(u.PhoneNumberConfirmed);
    public Task SetPhoneNumberConfirmedAsync(IdentityUser u, bool value, CancellationToken c) { u.PhoneNumberConfirmed = value; return Task.CompletedTask; }
    public Task SetAuthenticatorKeyAsync(IdentityUser u, string key, CancellationToken c) { authenticatorKeys[u.Id] = key; return Task.CompletedTask; }
    public Task<string?> GetAuthenticatorKeyAsync(IdentityUser u, CancellationToken c) => Task.FromResult(authenticatorKeys.GetValueOrDefault(u.Id));
    public Task<IList<Claim>> GetClaimsAsync(IdentityUser u, CancellationToken c) => Task.FromResult<IList<Claim>>(claims.GetOrAdd(u.Id, _ => []).ToList());
    public Task AddClaimsAsync(IdentityUser u, IEnumerable<Claim> values, CancellationToken c) { claims.GetOrAdd(u.Id, _ => []).AddRange(values); return Task.CompletedTask; }
    public Task ReplaceClaimAsync(IdentityUser u, Claim old, Claim value, CancellationToken c) { var list = claims.GetOrAdd(u.Id, _ => []); list.RemoveAll(x => x.Type == old.Type && x.Value == old.Value); list.Add(value); return Task.CompletedTask; }
    public Task RemoveClaimsAsync(IdentityUser u, IEnumerable<Claim> values, CancellationToken c) { claims.GetOrAdd(u.Id, _ => []).RemoveAll(x => values.Any(v => v.Type == x.Type && v.Value == x.Value)); return Task.CompletedTask; }
    public Task<IList<IdentityUser>> GetUsersForClaimAsync(Claim claim, CancellationToken c) => Task.FromResult<IList<IdentityUser>>(users.Values.Where(u => claims.GetOrAdd(u.Id, _ => []).Any(x => x.Type == claim.Type && x.Value == claim.Value)).ToList());
    public Task<IdentityResult> CreateAsync(IdentityRole r, CancellationToken c) { roles[r.Id] = r; return Task.FromResult(IdentityResult.Success); }
    public Task<IdentityResult> UpdateAsync(IdentityRole r, CancellationToken c) { roles[r.Id] = r; return Task.FromResult(IdentityResult.Success); }
    public Task<IdentityResult> DeleteAsync(IdentityRole r, CancellationToken c) { roles.TryRemove(r.Id, out _); return Task.FromResult(IdentityResult.Success); }
    public Task<string> GetRoleIdAsync(IdentityRole r, CancellationToken c) => Task.FromResult(r.Id);
    public Task<string?> GetRoleNameAsync(IdentityRole r, CancellationToken c) => Task.FromResult(r.Name);
    public Task SetRoleNameAsync(IdentityRole r, string? name, CancellationToken c) { r.Name = name; return Task.CompletedTask; }
    public Task<string?> GetNormalizedRoleNameAsync(IdentityRole r, CancellationToken c) => Task.FromResult(r.NormalizedName);
    public Task SetNormalizedRoleNameAsync(IdentityRole r, string? name, CancellationToken c) { r.NormalizedName = name; return Task.CompletedTask; }
    Task<IdentityRole?> IRoleStore<IdentityRole>.FindByIdAsync(string id, CancellationToken c) => Task.FromResult(roles.GetValueOrDefault(id));
    Task<IdentityRole?> IRoleStore<IdentityRole>.FindByNameAsync(string name, CancellationToken c) => Task.FromResult(roles.Values.SingleOrDefault(r => r.NormalizedName == name));
}
