using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Application.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Administration;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Profiles;
using Wusool.Web.Authentication;
namespace Wusool.IntegrationTests;

public sealed class InitialAdminInitializationTests
{
 [Fact] public async Task MissingDelivery_FailsBeforeCreatingAnyIdentityOrGrant()
 {
  using var f=new ProfileSqliteFixture();using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var service=ActivatorUtilities.CreateInstance<InitialAdminInitialization>(scope.ServiceProvider);
  var failure=await Assert.ThrowsAsync<ResourceFailure>(()=>service.Begin("Explicit owner approval 2026-11-08",default));Assert.Equal("EMAIL_UNAVAILABLE",failure.Code);Assert.Empty(await db.Users.ToListAsync());Assert.Empty(await db.Roles.ToListAsync());Assert.Empty(await db.RolePermissions.ToListAsync());Assert.Empty(await db.Set<PlatformSetting>().ToListAsync());
 }
 [Fact] public async Task EmailPasswordAndRealTotpProofRequired_ExactGrantsAndPermanentClosureAreAtomic()
 {
  // Existing isolated relational fixture tests token semantics only, never claims email delivery.
  using var f=new ProfileSqliteFixture();using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=new IdentityUser{UserName=InitialAdminInitialization.Email,Email=InitialAdminInitialization.Email,LockoutEnabled=true};Assert.True((await users.CreateAsync(user)).Succeeded);
  db.Add(new PlatformSetting{Key=InitialAdminInitialization.MarkerKey,ValueType="wusool.initial-admin.v1",Value=JsonSerializer.Serialize(new InitialAdminInitialization.State(user.Id,user.Email!,"email-pending","Isolated contract test",DateTimeOffset.UtcNow.AddHours(1))),UpdatedById=user.Id});await db.SaveChangesAsync();
  var service=ActivatorUtilities.CreateInstance<InitialAdminInitialization>(scope.ServiceProvider);var password="Aa1_"+Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
  Assert.Equal("EMAIL_PROOF_REJECTED",(await Assert.ThrowsAsync<ResourceFailure>(()=>service.VerifyAndPrepare("invalid",password,default))).Code);Assert.False((await users.FindByIdAsync(user.Id))!.EmailConfirmed);Assert.Empty(await db.Roles.ToListAsync());
  var token=await users.GenerateEmailConfirmationTokenAsync(user);var key=await service.VerifyAndPrepare(token,password,default);Assert.NotEmpty(key);Assert.True((await users.FindByIdAsync(user.Id))!.EmailConfirmed);Assert.Empty(await db.UserRoles.ToListAsync());Assert.Empty(await db.RolePermissions.ToListAsync());
  var originalHash=user.PasswordHash;var originalId=user.Id;
  Assert.Equal("EMAIL_PROOF_REJECTED",(await Assert.ThrowsAsync<ResourceFailure>(()=>service.RotatePendingAuthenticator(password,token,default))).Code);
  var rotationToken=await users.GenerateUserTokenAsync(user,users.Options.Tokens.EmailConfirmationTokenProvider,"Wusool.InitialAdmin.AuthenticatorRotation.v1");
  Assert.Equal("OWNER_PROOF_REQUIRED",(await Assert.ThrowsAsync<ResourceFailure>(()=>service.RotatePendingAuthenticator("wrong",rotationToken,default))).Code);
  var oldKey=key;key=await service.RotatePendingAuthenticator(password,rotationToken,default);Assert.NotEqual(oldKey,key);Assert.Equal(originalHash,user.PasswordHash);Assert.Equal(originalId,user.Id);Assert.False(await users.GetTwoFactorEnabledAsync(user));Assert.Empty(await db.UserRoles.ToListAsync());
  Assert.False(await users.VerifyTwoFactorTokenAsync(user,users.Options.Tokens.AuthenticatorTokenProvider,P0SecurityIntegrationTests.Totp(oldKey)));
  Assert.Equal("EMAIL_PROOF_REJECTED",(await Assert.ThrowsAsync<ResourceFailure>(()=>service.RotatePendingAuthenticator(password,rotationToken,default))).Code);
  Assert.Equal("OWNER_PROOF_REJECTED",(await Assert.ThrowsAsync<ResourceFailure>(()=>service.Activate("wrong",P0SecurityIntegrationTests.Totp(key),default))).Code);Assert.Empty(await db.Roles.ToListAsync());
  Assert.Equal(key,await service.ResumeEnrollment(password,default));await service.Activate(password,P0SecurityIntegrationTests.Totp(key),default);
  Assert.Equal(new[]{"Admin"},await users.GetRolesAsync(user));Assert.True(await users.GetTwoFactorEnabledAsync(user));Assert.Equal(AdminPermissions.Codes.Order(),(await db.PermissionDefinitions.Select(p=>p.Code).ToListAsync()).Order());Assert.Equal(6,await db.RolePermissions.CountAsync());
  Assert.Equal("activated",JsonSerializer.Deserialize<InitialAdminInitialization.State>((await db.Set<PlatformSetting>().SingleAsync()).Value)!.Phase);Assert.Equal(3,await db.Set<AuditEvent>().CountAsync(a=>a.ResourceType=="initial-admin"));
  Assert.Equal("INITIALIZATION_CLOSED",(await Assert.ThrowsAsync<ResourceFailure>(()=>service.RotatePendingAuthenticator(password,rotationToken,default))).Code);
  using var client=f.Client();await P0SecurityIntegrationTests.LoginMfa(client,new(user.Id,user.Email!,password),key);Assert.Equal(System.Net.HttpStatusCode.OK,(await client.GetAsync("/api/admin/analytics/operations?days=7")).StatusCode);
  Assert.Equal("INITIALIZATION_CLOSED",(await Assert.ThrowsAsync<ResourceFailure>(()=>service.Activate(password,P0SecurityIntegrationTests.Totp(key),default))).Code);Assert.Equal(6,await db.RolePermissions.CountAsync());
 }
 [Fact] public async Task ExistingIdentityOrExpiredMarkerCannotBeAdopted()
 {
  using var f=new ProfileSqliteFixture();using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=new IdentityUser{Email=InitialAdminInitialization.Email,UserName=InitialAdminInitialization.Email};Assert.True((await users.CreateAsync(user)).Succeeded);db.Add(new PlatformSetting{Key=InitialAdminInitialization.MarkerKey,ValueType="wusool.initial-admin.v1",Value=JsonSerializer.Serialize(new InitialAdminInitialization.State(user.Id,user.Email!,"mfa-pending","Expired test",DateTimeOffset.UtcNow.AddSeconds(-1)))});await db.SaveChangesAsync();var service=ActivatorUtilities.CreateInstance<InitialAdminInitialization>(scope.ServiceProvider);
  Assert.Equal("INITIALIZATION_CLOSED",(await Assert.ThrowsAsync<ResourceFailure>(()=>service.ResumeEnrollment("not-used",default))).Code);Assert.Empty(await db.UserRoles.ToListAsync());Assert.Empty(await db.RolePermissions.ToListAsync());
 }
}
