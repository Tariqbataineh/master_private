using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Authentication;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;

// In-process capture of test-only OTPs; never evidence of real SMTP/inbox delivery.
public sealed class EmailOtpTests
{
 sealed class Mail:IEmailOtpSender{public bool IsConfigured{get;set;}=true;public string Code="";public Task Send(string email,string code,CancellationToken ct){Code=code;return Task.CompletedTask;}}
 sealed class Clock:TimeProvider{public DateTimeOffset Now=DateTimeOffset.UtcNow;public override DateTimeOffset GetUtcNow()=>Now;}
 static ProfileSqliteFixture Fixture(Mail mail,Clock clock)=>new(customize:s=>{s.RemoveAll<IEmailOtpSender>();s.AddSingleton<IEmailOtpSender>(mail);s.RemoveAll<TimeProvider>();s.AddSingleton<TimeProvider>(clock);});
 static async Task Confirm(ProfileSqliteFixture f,TestAccount account){using var s=f.Factory.Services.CreateScope();var users=s.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var u=(await users.FindByIdAsync(account.Id))!;u.EmailConfirmed=true;Assert.True((await users.UpdateAsync(u)).Succeeded);f.Factory.Services.GetRequiredService<IConfiguration>()["Authentication:EmailOtpEnabled"]="true";}
 static Task<HttpResponseMessage> Login(HttpClient c,TestAccount a,string role,string? challenge=null,string? code=null)=>c.PostAsJsonAsync("/api/auth/login",new{email=a.Email,password=a.Password,role,emailCode=code,emailChallengeId=challenge});
 [Theory][InlineData("User")][InlineData("Admin")][InlineData("Organization")]
 public async Task Login_RequiresRealEmailChallenge_ConsumesIt_AndRejectsReplay(string role){
  var mail=new Mail();var clock=new Clock();using var f=Fixture(mail,clock);TestAccount a;if(role=="Organization"){var setup=await ManagementIntegrationTests.Setup(f);setup.admin.Dispose();a=setup.representative;}else a=await f.Account(role);await Confirm(f,a);using var c=f.Client();await RefreshCsrfAsync(c);
  var first=await Login(c,a,role);Assert.Equal(HttpStatusCode.Forbidden,first.StatusCode);var challenge=(await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("challengeId").GetString();
  Assert.Equal(HttpStatusCode.TooManyRequests,(await Login(c,a,role)).StatusCode);
  Assert.Equal(HttpStatusCode.Unauthorized,(await Login(c,a,role,challenge,mail.Code=="000000"?"000001":"000000")).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await Login(c,a,role,challenge,mail.Code)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/api/auth/me")).StatusCode);
  using var replay=f.Client();await RefreshCsrfAsync(replay);Assert.Equal(HttpStatusCode.Unauthorized,(await Login(replay,a,role,challenge,mail.Code)).StatusCode);
  using var scope=f.Factory.Services.CreateScope();Assert.False(await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().UserTokens.AnyAsync(t=>t.UserId==a.Id&&t.LoginProvider=="Wusool.EmailOtp.v1"&&t.Name=="login"));
 }
 [Fact]public async Task Expiration_AttemptLimit_UnconfirmedEmail_AndMissingTransport_FailClosed(){
  var mail=new Mail();var clock=new Clock();using var f=Fixture(mail,clock);var a=await f.Account();f.Factory.Services.GetRequiredService<IConfiguration>()["Authentication:EmailOtpEnabled"]="true";using var c=f.Client();await RefreshCsrfAsync(c);
  Assert.Equal(HttpStatusCode.Forbidden,(await Login(c,a,"User")).StatusCode);Assert.Equal("",mail.Code);await Confirm(f,a);mail.IsConfigured=false;Assert.Equal(HttpStatusCode.ServiceUnavailable,(await Login(c,a,"User")).StatusCode);mail.IsConfigured=true;
  var first=await Login(c,a,"User");var id=(await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("challengeId").GetString();var code=mail.Code;clock.Now=clock.Now.AddMinutes(6);Assert.Equal(HttpStatusCode.Unauthorized,(await Login(c,a,"User",id,code)).StatusCode);
  first=await Login(c,a,"User");id=(await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("challengeId").GetString();code=mail.Code;for(int i=0;i<5;i++)Assert.Equal(HttpStatusCode.Unauthorized,(await Login(c,a,"User",id,code=="000000"?"000001":"000000")).StatusCode);Assert.Equal(HttpStatusCode.Unauthorized,(await Login(c,a,"User",id,code)).StatusCode);
 }
 [Fact]public async Task AdminStepUp_UsesSeparateSessionBoundEmailCode(){
  var mail=new Mail();var clock=new Clock();using var f=Fixture(mail,clock);var a=await f.Account("Admin");await Confirm(f,a);await P0SecurityIntegrationTests.Grant(f,"security.permissions.manage");using var c=f.Client();await RefreshCsrfAsync(c);
  var first=await Login(c,a,"Admin");var id=(await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("challengeId").GetString();var loginCode=mail.Code;Assert.Equal(HttpStatusCode.OK,(await Login(c,a,"Admin",id,loginCode)).StatusCode);await RefreshCsrfAsync(c);
  Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/api/admin/security/permissions")).StatusCode);
  var step=await c.PostAsJsonAsync("/api/auth/admin-step-up",new{currentPassword=a.Password});Assert.Equal(HttpStatusCode.OK,step.StatusCode);var stepId=(await step.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("challengeId").GetString();
  Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync("/api/auth/admin-step-up",new{currentPassword=a.Password,emailChallengeId=id,emailCode=loginCode})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await c.PostAsJsonAsync("/api/auth/admin-step-up",new{currentPassword=a.Password,emailChallengeId=stepId,emailCode=mail.Code})).StatusCode);Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/api/admin/security/permissions")).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync("/api/auth/admin-step-up",new{currentPassword=a.Password,emailChallengeId=stepId,emailCode=mail.Code})).StatusCode);
 }
 [Fact]public async Task RecoverySecurityStampChange_InvalidatesOutstandingEmailCode(){
  var mail=new Mail();var clock=new Clock();using var f=Fixture(mail,clock);var a=await f.Account();await Confirm(f,a);using var c=f.Client();await RefreshCsrfAsync(c);
  var first=await Login(c,a,"User");var id=(await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("challengeId").GetString();var code=mail.Code;
  using(var scope=f.Factory.Services.CreateScope()){var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=(await users.FindByIdAsync(a.Id))!;Assert.True((await users.UpdateSecurityStampAsync(user)).Succeeded);}
  Assert.Equal(HttpStatusCode.Unauthorized,(await Login(c,a,"User",id,code)).StatusCode);
 }
}
