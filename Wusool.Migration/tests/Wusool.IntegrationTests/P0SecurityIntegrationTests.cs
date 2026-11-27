using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Schema.Security;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Authentication;
using Wusool.Tests;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

// Reuses the existing isolated relational fixture. Never creates accounts,
// roles, grants or a second database on the actual Wusool_Dev SQL Server.
public sealed class P0SecurityIntegrationTests
{
 internal static string Totp(string key)
 {
  const string alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";var bytes=new List<byte>();int bits=0,value=0;
  foreach(var c in key){value=(value<<5)|alphabet.IndexOf(c);bits+=5;if(bits>=8){bits-=8;bytes.Add((byte)(value>>bits));}}
  var counter=new byte[8];BinaryPrimitives.WriteInt64BigEndian(counter,DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30);
  var h=HMACSHA1.HashData(bytes.ToArray(),counter);var offset=h[^1]&15;var n=BinaryPrimitives.ReadInt32BigEndian(h.AsSpan(offset,4))&0x7fffffff;return (n%1000000).ToString("D6");
 }
 internal static async Task<string> EnableMfa(ProfileSqliteFixture f,TestAccount account)
 {
  using var scope=f.Factory.Services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=(await users.FindByIdAsync(account.Id))!;user.EmailConfirmed=true;Assert.True((await users.UpdateAsync(user)).Succeeded);Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);var key=(await users.GetAuthenticatorKeyAsync(user))!;Assert.True((await users.SetTwoFactorEnabledAsync(user,true)).Succeeded);return key;
 }
 internal static async Task Grant(ProfileSqliteFixture f,params string[] codes)
 {
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var role=await db.Roles.SingleAsync(r=>r.Name=="Admin");
  foreach(var code in codes){var p=await db.PermissionDefinitions.SingleOrDefaultAsync(p=>p.Code==code);if(p==null){p=new(){Code=code};db.Add(p);}if(!await db.RolePermissions.AnyAsync(r=>r.RoleId==role.Id&&r.PermissionId==p.Id))db.Add(new RolePermission{RoleId=role.Id,PermissionId=p.Id});}await db.SaveChangesAsync();
 }
 internal static async Task LoginMfa(HttpClient c,TestAccount a,string key,string role="Admin")
 {await RefreshCsrfAsync(c);Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/auth/login",new{a.Email,Password=a.Password,Role=role,authenticatorCode=Totp(key)})).StatusCode);await RefreshCsrfAsync(c);}
 internal static async Task StepUp(HttpClient c,TestAccount a,string key)
 {await RefreshCsrfAsync(c);Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/auth/admin-step-up",new{currentPassword=a.Password,authenticatorCode=Totp(key)})).StatusCode);}

 [Fact] public async Task EnrollmentRequiresPasswordCsrfAndConfirmedEmail_ThenMfaSurvivesPrincipalRenewal()
 {
  using var f=new ProfileSqliteFixture(accounts:true);var a=await f.Account();using var c=f.Client();Assert.Equal(HttpStatusCode.OK,(await LoginAsync(c,a)).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/auth/mfa/setup",new{currentPassword=a.Password})).StatusCode);await RefreshCsrfAsync(c);
  Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync("/api/auth/mfa/setup",new{currentPassword=a.Password})).StatusCode);
  using(var scope=f.Factory.Services.CreateScope()){var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=(await users.FindByIdAsync(a.Id))!;user.EmailConfirmed=true;Assert.True((await users.UpdateAsync(user)).Succeeded);}
  var setup=await c.PostAsJsonAsync("/api/auth/mfa/setup",new{currentPassword=a.Password});Assert.Equal(HttpStatusCode.OK,setup.StatusCode);Assert.Contains("no-store",setup.Headers.CacheControl!.ToString());var key=(await setup.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sharedKey").GetString()!;
  await RefreshCsrfAsync(c);Assert.Equal(HttpStatusCode.NoContent,(await c.PostAsJsonAsync("/api/auth/mfa/confirm",new{currentPassword=a.Password,authenticatorCode=Totp(key)})).StatusCode);
  Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/auth/me")).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await LoginAsync(c,a)).StatusCode);
  await LoginMfa(c,a,key,"User");for(var i=0;i<3;i++)Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/api/auth/me")).StatusCode);
  Assert.Equal(HttpStatusCode.Conflict,(await c.PostAsJsonAsync("/api/auth/mfa/setup",new{currentPassword=a.Password})).StatusCode);
 }
 [Fact] public async Task StoredPermissionsAreRequiredAndRevocationAppliesToExistingCookies()
 {
  using var f=new ProfileSqliteFixture();var a=await f.Account("Admin");var key=await EnableMfa(f,a);using var c=f.Client();await LoginMfa(c,a,key);
  Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/api/admin/accounts")).StatusCode);await Grant(f,"security.accounts.read");
  Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/api/admin/accounts")).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/admin/actions/admin/accounts")).StatusCode);
  using(var s=f.Factory.Services.CreateScope()){var db=s.ServiceProvider.GetRequiredService<WusoolDbContext>();db.RemoveRange(db.RolePermissions);await db.SaveChangesAsync();}
  Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/api/admin/accounts")).StatusCode);
 }
 [Fact] public async Task SensitiveAccountActionNeedsSessionBoundMfaStepUp_AndRetainsConcurrency()
 {
  var clock=new AuthenticationWebFactory.TestClock();using var f=new ProfileSqliteFixture(customize:s=>s.AddSingleton<TimeProvider>(clock));var a=await f.Account("Admin");var u=await f.Account();var key=await EnableMfa(f,a);await Grant(f,"security.accounts.read","security.accounts.manage");
  using var c=f.Client();using var another=f.Client();await LoginMfa(c,a,key);await LoginMfa(another,a,key);
  string version;using(var s=f.Factory.Services.CreateScope())version=(await s.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().FindByIdAsync(u.Id))!.ConcurrencyStamp!;
  var input=new{version,locked=true,reason="Verified isolated account lock"};
  Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync($"/api/admin/accounts/{u.Id}/lock",input)).StatusCode);
  await StepUp(c,a,key);
  Assert.Equal(HttpStatusCode.Forbidden,(await another.PostAsJsonAsync($"/api/admin/accounts/{u.Id}/lock",input)).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync($"/api/admin/accounts/{u.Id}/lock",input)).StatusCode);
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await c.PostAsJsonAsync($"/api/admin/accounts/{u.Id}/lock",input)).StatusCode);
  clock.Advance(TimeSpan.FromMinutes(6));
  Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync($"/api/admin/accounts/{u.Id}/lock",input)).StatusCode);
 }
 [Fact] public async Task AdminGrantRequiresIndependentReviewerAndInvalidatesTargetCookie()
 {
  using var f=new ProfileSqliteFixture();var a=await f.Account("Admin");var b=await f.Account("Admin");var target=await f.Account();var ka=await EnableMfa(f,a);var kb=await EnableMfa(f,b);var kt=await EnableMfa(f,target);await Grant(f,"security.admins.manage");
  using var ca=f.Client();using var cb=f.Client();using var ct=f.Client();await LoginMfa(ca,a,ka);await LoginMfa(cb,b,kb);await LoginMfa(ct,target,kt,"User");await StepUp(ca,a,ka);await StepUp(cb,b,kb);
  var command=Guid.NewGuid();var input=new{commandId=command,targetUserId=target.Id,operation="grant-admin",reason="Independent isolated security review"};var created=await ca.PostAsJsonAsync("/api/admin/security/privileged-requests",input);Assert.Equal(HttpStatusCode.OK,created.StatusCode);var row=await created.Content.ReadFromJsonAsync<JsonElement>();var id=row.GetProperty("id").GetGuid();var version=row.GetProperty("version").GetGuid();
  Assert.Equal(HttpStatusCode.Forbidden,(await ct.PostAsJsonAsync("/api/admin/security/privileged-requests",input)).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await ca.PostAsJsonAsync("/api/admin/security/privileged-requests",new{commandId=Guid.NewGuid(),targetUserId=a.Id,operation="grant-admin",reason="Self escalation rejected"})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await ca.PostAsJsonAsync("/api/admin/security/privileged-requests",input)).StatusCode);
  var review=new{version,approve=true,reason="Independent approver"};Assert.Equal(HttpStatusCode.Forbidden,(await ca.PostAsJsonAsync($"/api/admin/security/privileged-requests/{id}/review",review)).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await cb.PostAsJsonAsync($"/api/admin/security/privileged-requests/{id}/review",review)).StatusCode);
  Assert.Equal(HttpStatusCode.Unauthorized,(await ct.GetAsync("/api/auth/me")).StatusCode);
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await cb.PostAsJsonAsync($"/api/admin/security/privileged-requests/{id}/review",review)).StatusCode);
  using var s=f.Factory.Services.CreateScope();var manager=s.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();Assert.Equal(new[]{"Admin"},await manager.GetRolesAsync((await manager.FindByIdAsync(target.Id))!));
 }
 [Fact] public async Task ExpiredRequestsCannotChangeRoles_AndPermissionEditorCannotBootstrapItself()
 {
  using var f=new ProfileSqliteFixture();var a=await f.Account("Admin");var b=await f.Account("Admin");var u=await f.Account();var ka=await EnableMfa(f,a);var kb=await EnableMfa(f,b);await EnableMfa(f,u);await Grant(f,"security.admins.manage");using var ca=f.Client();using var cb=f.Client();await LoginMfa(ca,a,ka);await LoginMfa(cb,b,kb);await StepUp(ca,a,ka);await StepUp(cb,b,kb);
  Assert.Equal(HttpStatusCode.Forbidden,(await ca.GetAsync("/api/admin/security/permissions")).StatusCode);
  var result=await ca.PostAsJsonAsync("/api/admin/security/privileged-requests",new{commandId=Guid.NewGuid(),targetUserId=u.Id,operation="grant-admin",reason="Expiry test"});Assert.Equal(HttpStatusCode.OK,result.StatusCode);var id=(await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();Guid version;
  using(var s=f.Factory.Services.CreateScope()){var db=s.ServiceProvider.GetRequiredService<WusoolDbContext>();var row=await db.PrivilegedAccessRequests.SingleAsync(r=>r.Id==id);row.ExpiresAt=DateTimeOffset.UtcNow.AddMinutes(-1);await db.SaveChangesAsync();version=row.Version;}
  Assert.Equal(HttpStatusCode.Conflict,(await cb.PostAsJsonAsync($"/api/admin/security/privileged-requests/{id}/review",new{version,approve=true,reason="Expired request"})).StatusCode);
 }
 [Fact] public async Task PermissionEditorUsesExactVersionsAndCannotGrantAdminCapabilitiesToUserRole()
 {
  using var f=new ProfileSqliteFixture();var a=await f.Account("Admin");await f.Account();var key=await EnableMfa(f,a);await Grant(f,"security.permissions.manage");using var c=f.Client();await LoginMfa(c,a,key);await StepUp(c,a,key);
  string roleId,userRole;using(var s=f.Factory.Services.CreateScope()){var db=s.ServiceProvider.GetRequiredService<WusoolDbContext>();roleId=(await db.Roles.SingleAsync(r=>r.Name=="Admin")).Id;userRole=(await db.Roles.SingleAsync(r=>r.Name=="User")).Id;}
  Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync("/api/admin/security/permissions",new{roleId=userRole,code="admin.write",granted=true,version=(Guid?)null,reason="Rejected cross-role grant"})).StatusCode);
  var grant=new{roleId,code="admin.read",granted=true,version=(Guid?)null,reason="Explicit allow"};Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/admin/security/permissions",grant)).StatusCode);Assert.Equal(HttpStatusCode.PreconditionFailed,(await c.PostAsJsonAsync("/api/admin/security/permissions",grant)).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/admin/security/permissions",new{roleId,code="invented.superuser",granted=true,version=(Guid?)null,reason="Rejected unknown code"})).StatusCode);
 }
 [Fact] public async Task DisabledSqlAccountCannotUseItsCookieOrObtainANewSession()
 {
  using var f=new ProfileSqliteFixture();var a=await f.Account();using var c=f.Client();await LoginAsync(c,a);
  using(var s=f.Factory.Services.CreateScope()){var db=s.ServiceProvider.GetRequiredService<WusoolDbContext>();db.Add(new AccountSecurityState{UserId=a.Id,DisabledAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync();}
  Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/auth/me")).StatusCode);Assert.NotEqual(HttpStatusCode.OK,(await LoginAsync(c,a)).StatusCode);
 }
 [Fact] public async Task NeutralRecoveryPagesUseRealServerAdaptersWithoutLocalAuthentication()
 {
  using var f=new ProfileSqliteFixture(accounts:true);using var c=f.Client();foreach(var route in new[]{"/account/forgot-password","/account/reset-password"}){var response=await c.GetAsync(route);Assert.Equal(HttpStatusCode.OK,response.StatusCode);var html=await response.Content.ReadAsStringAsync();Assert.Contains("/migration/accounts/auth.js",html);Assert.DoesNotContain("assets/services/local.js",html);}
 }
 [Fact] public async Task StoredAuthenticationMethodClaimCannotMintMfaProof()
 {
  using var f=new ProfileSqliteFixture();var a=await f.Account();using var scope=f.Factory.Services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=(await users.FindByIdAsync(a.Id))!;
  Assert.True((await users.AddClaimAsync(user,new System.Security.Claims.Claim("amr","mfa"))).Succeeded);
  var principal=await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<IdentityUser>>().CreateAsync(user);Assert.False(principal.HasClaim("amr","mfa"));
 }
 [Fact] public async Task PasswordOnlyAdminCanEnrollButCannotAccessAdminBusinessResources()
 {
  using var f=new ProfileSqliteFixture(accounts:true);var a=await f.Account("Admin");await Grant(f,"admin.read","security.accounts.read");using var c=f.Client();await LoginAsync(c,a,"Admin");
  Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/api/admin/accounts")).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/admin/html/admin-dashboard.html")).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/admin/html/admin-security-center.html")).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/api/auth/security-context")).StatusCode);
 }
}
