using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wusool.Application.Profiles;
using Wusool.Domain.Profiles;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;

public sealed class AccountCompletionTests
{
 private sealed class Mail:IRegistrationEmail,IAccountEmail{
  public bool IsConfigured=>true;public string? Id;public string? Token;
  public Task SendConfirmationAsync(string email,string id,string token,CancellationToken ct){Id=id;Token=token;return Task.CompletedTask;}
  public Task SendResetAsync(string email,string id,string token,CancellationToken ct){Id=id;Token=token;return Task.CompletedTask;}
 }
 private static string Secret()=>"Aa1_"+Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
 private static ProfileSqliteFixture Fixture(Mail mail)=>new(customize:s=>{s.RemoveAll<IAccountEmail>();s.RemoveAll<IRegistrationEmail>();s.AddSingleton<IAccountEmail>(mail);s.AddSingleton<IRegistrationEmail>(mail);},registration:true,accounts:true);
 [Fact]public async Task ChangePassword_RequiresCsrfAndOldPassword_RevokesAllCookies(){
  using var f=new ProfileSqliteFixture();var account=await f.Account();using var a=f.Client();using var b=f.Client();Assert.Equal(HttpStatusCode.OK,(await LoginAsync(a,account)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await LoginAsync(b,account)).StatusCode);
  var password=Secret();var input=new{currentPassword=account.Password,newPassword=password,confirmPassword=password};
  Assert.Equal(HttpStatusCode.BadRequest,(await a.PostAsJsonAsync("/api/auth/change-password",input)).StatusCode);await RefreshCsrfAsync(a);
  Assert.Equal(HttpStatusCode.BadRequest,(await a.PostAsJsonAsync("/api/auth/change-password",new{currentPassword="incorrect",newPassword=password,confirmPassword=password})).StatusCode);
  Assert.Equal(HttpStatusCode.NoContent,(await a.PostAsJsonAsync("/api/auth/change-password",input)).StatusCode);
  Assert.Equal(HttpStatusCode.Unauthorized,(await a.GetAsync("/api/auth/me")).StatusCode);Assert.Equal(HttpStatusCode.Unauthorized,(await b.GetAsync("/api/auth/me")).StatusCode);
  Assert.Equal(HttpStatusCode.Unauthorized,(await LoginAsync(b,account)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await LoginAsync(b,new(account.Id,account.Email,password))).StatusCode);
 }
 [Fact]public async Task RevokeSessions_RejectsMassAssignmentAndInvalidPassword(){
  using var f=new ProfileSqliteFixture();var account=await f.Account();using var c=f.Client();await LoginAsync(c,account);await RefreshCsrfAsync(c);
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/auth/revoke-sessions",new{currentPassword=account.Password,role="Admin"})).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/auth/revoke-sessions",new{currentPassword="incorrect"})).StatusCode);
  Assert.Equal(HttpStatusCode.NoContent,(await c.PostAsJsonAsync("/api/auth/revoke-sessions",new{currentPassword=account.Password})).StatusCode);Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/auth/me")).StatusCode);
 }
 [Fact]public async Task Recovery_UnconfiguredDeliveryCannotClaimSuccess(){
  using var f=new ProfileSqliteFixture();using var c=f.Client();await RefreshCsrfAsync(c);Assert.Equal(HttpStatusCode.ServiceUnavailable,(await c.PostAsJsonAsync("/api/auth/forgot-password",new{email="missing@example.invalid"})).StatusCode);
 }
 [Fact]public async Task Recovery_VerifiedEmailToken_IsSingleUseAndRevokesExistingSession(){
  var mail=new Mail();using var f=Fixture(mail);var account=await f.Account();using(var scope=f.Factory.Services.CreateScope()){var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=(await users.FindByIdAsync(account.Id))!;user.EmailConfirmed=true;Assert.True((await users.UpdateAsync(user)).Succeeded);}
  using var c=f.Client();using var signed=f.Client();await LoginAsync(signed,account);await RefreshCsrfAsync(c);
  Assert.Equal(HttpStatusCode.Accepted,(await c.PostAsJsonAsync("/api/auth/forgot-password",new{email=account.Email})).StatusCode);Assert.NotNull(mail.Token);
  var password=Secret();var input=new{userId=mail.Id,token=mail.Token,newPassword=password,confirmPassword=password};
  Assert.Equal(HttpStatusCode.NoContent,(await c.PostAsJsonAsync("/api/auth/reset-password",input)).StatusCode);Assert.Equal(HttpStatusCode.Unauthorized,(await signed.GetAsync("/api/auth/me")).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/auth/reset-password",input)).StatusCode);
 }
 private static MultipartFormDataContent Organization(string address,string password,bool valid=true){
  var form=new MultipartFormDataContent();form.Add(new StringContent(JsonSerializer.Serialize(new{organizationType="private",organizationCategory="bank",organizationName="Isolated review request",registrationNumber="test-reference",representativeName="Test representative",jobTitle="Representative",email=address,phoneNumber="0790000000",address="Test-only address",password,confirmPassword=password,terms=true})),"details");
  var content=new ByteArrayContent(Encoding.ASCII.GetBytes(valid?"%PDF-1.7\nTest evidence\n%%EOF":"not a PDF"));content.Headers.ContentType=new("application/pdf");form.Add(content,"document","evidence.pdf");return form;
 }
 [Fact]public async Task OrganizationRegistration_EmailAndAdminReviewRequired_NoAutomaticPrivileges(){
  var mail=new Mail();using var f=Fixture(mail);await f.Account();var admin=await f.Account("Admin");var adminKey=await P0SecurityIntegrationTests.EnableMfa(f,admin);await P0SecurityIntegrationTests.Grant(f,"security.accounts.read","security.accounts.manage");using var c=f.Client();await RefreshCsrfAsync(c);
  var address="org-"+Guid.NewGuid().ToString("N")+"@example.invalid";var password=Secret();using(var bad=Organization(address,password,false))Assert.Equal(HttpStatusCode.UnsupportedMediaType,(await c.PostAsync("/api/auth/organization-register",bad)).StatusCode);
  using var form=Organization(address,password);var created=await c.PostAsync("/api/auth/organization-register",form);Assert.Equal(HttpStatusCode.Accepted,created.StatusCode);Assert.NotNull(mail.Id);
  var account=new TestAccount(mail.Id!,address,password);Assert.NotEqual(HttpStatusCode.OK,(await LoginAsync(c,account,"Organization")).StatusCode);
  await RefreshCsrfAsync(c);Assert.Equal(HttpStatusCode.NoContent,(await c.PostAsJsonAsync("/api/auth/confirm-email",new{userId=mail.Id,token=mail.Token})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await LoginAsync(c,account,"Organization")).StatusCode);
  Assert.Equal("User",(await c.GetFromJsonAsync<JsonElement>("/api/auth/me")).GetProperty("role").GetString());
  Assert.Equal("pending",(await c.GetFromJsonAsync<JsonElement>("/org/onboarding/status")).GetProperty("state").GetString());
  Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/org/actions/organizations/me/branches")).StatusCode);
  await RefreshCsrfAsync(c);await c.PostAsync("/api/auth/logout",null);await RefreshCsrfAsync(c);
  using var adminClient=f.Client();await P0SecurityIntegrationTests.LoginMfa(adminClient,admin,adminKey);await P0SecurityIntegrationTests.StepUp(adminClient,admin,adminKey);
  var requests=await adminClient.GetFromJsonAsync<JsonElement>("/api/admin/organization-registrations");var request=requests[0];var id=request.GetProperty("id").GetGuid();var version=request.GetProperty("version").GetGuid();
  Assert.Equal(HttpStatusCode.OK,(await adminClient.GetAsync($"/api/admin/organization-registrations/{id}/document")).StatusCode);
  Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync($"/api/admin/organization-registrations/{id}/document")).StatusCode);
  f.Queries.Reset();var decision=new{version,approve=true,reason="Isolated explicit review"};Assert.Equal(HttpStatusCode.OK,(await adminClient.PostAsJsonAsync($"/api/admin/organization-registrations/{id}/review",decision)).StatusCode);
  Assert.DoesNotContain(f.Queries.Commands,sql=>sql.Contains("DocumentContent",StringComparison.Ordinal));
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await adminClient.PostAsJsonAsync($"/api/admin/organization-registrations/{id}/review",decision)).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await LoginAsync(c,account,"Organization")).StatusCode);var me=await c.GetFromJsonAsync<JsonElement>("/api/auth/me");Assert.Equal("Organization",me.GetProperty("role").GetString());
  Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/org/html/organization-dashboard.html")).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/api/organizations/me/portal/dashboard")).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/api/admin/organization-registrations")).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync("/api/organizations/me/portal/dashboard?organizationId="+Guid.NewGuid())).StatusCode);
  using var s=f.Factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<WusoolDbContext>();var member=await db.Set<OrganizationMembership>().SingleAsync();Assert.True(member.Active);Assert.False(member.AllBranches||member.ServiceManagement||member.BookingManagement||member.QueueManagement||member.Reporting||member.AccessibilityEvidence||member.AuditHistory);
 }
 [Fact]public async Task OrganizationRejection_RequiresPrivilegedReview_AndNeverCreatesMembership(){
  var mail=new Mail();using var f=Fixture(mail);await f.Account();var admin=await f.Account("Admin");var key=await P0SecurityIntegrationTests.EnableMfa(f,admin);await P0SecurityIntegrationTests.Grant(f,"security.accounts.read","security.accounts.manage");
  using var c=f.Client();var address="org-reject-"+Guid.NewGuid().ToString("N")+"@example.invalid";var password=Secret();
  using(var noCsrf=Organization(address,password))Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync("/api/auth/organization-register",noCsrf)).StatusCode);
  await RefreshCsrfAsync(c);using var form=Organization(address,password);Assert.Equal(HttpStatusCode.Accepted,(await c.PostAsync("/api/auth/organization-register",form)).StatusCode);
  using(var duplicate=Organization(address,password))Assert.Equal(HttpStatusCode.Conflict,(await c.PostAsync("/api/auth/organization-register",duplicate)).StatusCode);
  using var a=f.Client();await P0SecurityIntegrationTests.LoginMfa(a,admin,key);
  var rows=await a.GetFromJsonAsync<JsonElement>("/api/admin/organization-registrations");var row=rows[0];var id=row.GetProperty("id").GetGuid();var version=row.GetProperty("version").GetGuid();var endpoint=$"/api/admin/organization-registrations/{id}/review";
  Assert.Equal(HttpStatusCode.Forbidden,(await a.PostAsJsonAsync(endpoint,new{version,approve=true,reason="Fresh privileged proof required"})).StatusCode);
  await P0SecurityIntegrationTests.StepUp(a,admin,key);
  Assert.Equal(HttpStatusCode.BadRequest,(await a.PostAsJsonAsync(endpoint,new{version,approve=false,reason=" "})).StatusCode);
  Assert.Equal(HttpStatusCode.Conflict,(await a.PostAsJsonAsync(endpoint,new{version,approve=true,reason="Email not verified"})).StatusCode);
  Assert.Equal(HttpStatusCode.NoContent,(await c.PostAsJsonAsync("/api/auth/confirm-email",new{userId=mail.Id,token=mail.Token})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await LoginAsync(c,new(mail.Id!,address,password),"Organization")).StatusCode);await RefreshCsrfAsync(c);
  Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync(endpoint,new{version,approve=true,reason="Applicant cannot approve"})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await a.PostAsJsonAsync(endpoint,new{version,approve=false,reason="Isolated rejection test"})).StatusCode);
  Assert.Equal("rejected",(await c.GetFromJsonAsync<JsonElement>("/org/onboarding/status")).GetProperty("state").GetString());
  using var rejected=f.Client();var rejectedLogin=await LoginAsync(rejected,new(mail.Id!,address,password),"Organization");Assert.Equal(HttpStatusCode.OK,rejectedLogin.StatusCode);Assert.Equal("/org/html/registration-pending.html",(await rejectedLogin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("next").GetString());
  Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/org/actions/organizations/me/branches")).StatusCode);
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.False(await db.Set<OrganizationMembership>().AnyAsync(m=>m.UserId==mail.Id));Assert.Null((await db.Set<OrganizationRegistrationRequest>().SingleAsync(r=>r.Id==id)).OrganizationId);
 }
 [Fact]public async Task AdminLock_AuthorizationConcurrencyAndImmediateSessionRevocation(){
  using var f=new ProfileSqliteFixture();var user=await f.Account();var admin=await f.Account("Admin");var adminKey=await P0SecurityIntegrationTests.EnableMfa(f,admin);await P0SecurityIntegrationTests.Grant(f,"security.accounts.read","security.accounts.manage");using var c=f.Client();using var a=f.Client();await LoginAsync(c,user);await P0SecurityIntegrationTests.LoginMfa(a,admin,adminKey);await P0SecurityIntegrationTests.StepUp(a,admin,adminKey);
  Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/api/admin/accounts")).StatusCode);f.Queries.Reset();var result=await a.GetFromJsonAsync<JsonElement>("/api/admin/accounts");var projection=Assert.Single(f.Queries.Commands,x=>x.Contains("AspNetUserRoles",StringComparison.Ordinal)&&x.Contains("ORDER BY",StringComparison.Ordinal));Assert.DoesNotContain("PasswordHash",projection);Assert.DoesNotContain("SecurityStamp",projection);
  var record=result.GetProperty("items").EnumerateArray().Single(x=>x.GetProperty("id").GetString()==user.Id);var version=record.GetProperty("version").GetString();
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await a.PostAsJsonAsync($"/api/admin/accounts/{user.Id}/lock",new{version="stale",locked=true,reason="Test"})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await a.PostAsJsonAsync($"/api/admin/accounts/{user.Id}/lock",new{version,locked=true,reason="Explicit security lock"})).StatusCode);Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/auth/me")).StatusCode);
 }
 [Fact]public async Task DevelopmentDocuments_UseServerAdaptersWithoutLocalHandlers(){
  using var f=new ProfileSqliteFixture(registration:true,accounts:true);using var c=f.Client();foreach(var route in new[]{"/visitor/html/login.html","/org/html/organization-login.html","/admin/html/admin-login.html","/org/html/organization-register.html","/org/html/forgot-password.html","/org/html/reset-password.html"}){
   var html=await c.GetStringAsync(route);Assert.Contains("/migration/accounts/",html);Assert.DoesNotContain("assets/services/local.js",html);Assert.DoesNotContain("assets/storage-adapter.js",html);Assert.DoesNotContain("/migration/frontend/ui.js",html);
   Assert.True(html.IndexOf("service-registry.js",StringComparison.Ordinal)<html.IndexOf("/migration/accounts/page-runtime.js",StringComparison.Ordinal));
  }
 }
}
