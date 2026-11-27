using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Profiles;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;

// No successful delivery is simulated. Provider doubles ONLY fail; protocol peer ONLY refuses TLS.
public sealed class SmtpIntegrationTests
{
 sealed class RefusedMail:ISmtpEmailTransport
 {
  public bool IsConfigured=>true;public int Attempts;public Action<MailMessage>? Inspect;
  public Task SendAsync(MailMessage message,CancellationToken ct){Attempts++;Inspect?.Invoke(message);throw new ResourceFailure(503,"EMAIL_UNAVAILABLE","Deliberate provider refusal in isolated test; no message delivered.");}
 }
 static ProfileSqliteFixture Fixture(RefusedMail mail)=>new(customize:s=>{s.RemoveAll<ISmtpEmailTransport>();s.AddSingleton<ISmtpEmailTransport>(mail);},registration:true,accounts:true);
 static IConfiguration Configure(ProfileSqliteFixture f){var c=f.Factory.Services.GetRequiredService<IConfiguration>();c["RegistrationEmail:From"]="sender@example.invalid";c["RegistrationEmail:PublicOrigin"]="https://wusool.example.invalid";return c;}
 static async Task Confirm(ProfileSqliteFixture f,TestAccount account){using var scope=f.Factory.Services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=(await users.FindByIdAsync(account.Id))!;user.EmailConfirmed=true;Assert.True((await users.UpdateAsync(user)).Succeeded);}
 [Fact] public async Task ConfirmationEmail_PreservesFragmentCredentialInExplicitHtmlAnchor()
 {
  const string token="encoding-only-test+/= &%";var inspected=false;
  var mail=new RefusedMail{Inspect=message=>{
   Assert.Equal(2,message.AlternateViews.Count);
   var htmlView=message.AlternateViews.Single(v=>v.ContentType.MediaType=="text/html");
   using var reader=new StreamReader(htmlView.ContentStream);var html=reader.ReadToEnd();
   var encoded=html.Split("href=\"")[1].Split('"')[0];var link=new Uri(WebUtility.HtmlDecode(encoded));
   Assert.Equal("https://localhost:7268/visitor/html/register.html",link.GetLeftPart(UriPartial.Path));Assert.Equal("",link.Query);
   using var value=System.Text.Json.JsonDocument.Parse(Uri.UnescapeDataString(link.Fragment["#confirm=".Length..]));
   Assert.Equal(token,value.RootElement.GetProperty("token").GetString());Assert.Equal("encoding-test",value.RootElement.GetProperty("userId").GetString());Assert.Contains("computer running WUSOOL",html);inspected=true;
  }};
  var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"RegistrationEmail:From","sender@example.invalid"},{"RegistrationEmail:PublicOrigin","https://localhost:7268"}}).Build();
  await Assert.ThrowsAsync<ResourceFailure>(()=>new SmtpRegistrationEmail(config,mail).SendConfirmationAsync("recipient@example.invalid","encoding-test",token,default));Assert.True(inspected);
 }
 [Fact] public async Task SmtpRefusesPlaintextBeforeCredentialsOrMailAreSent()
 {
  var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var port=((IPEndPoint)listener.LocalEndpoint).Port;var commands=new List<string>();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
  var peer=Task.Run(async()=>{using var client=await listener.AcceptTcpClientAsync(timeout.Token);await using var stream=client.GetStream();using var read=new StreamReader(stream,Encoding.ASCII);await using var write=new StreamWriter(stream,Encoding.ASCII){AutoFlush=true,NewLine="\r\n"};await write.WriteLineAsync("220 negative-test.invalid ESMTP");try{while(await read.ReadLineAsync(timeout.Token) is {} line){commands.Add(line.Split(' ')[0]);if(line.StartsWith("EHLO",StringComparison.OrdinalIgnoreCase))await write.WriteAsync("250-negative-test.invalid\r\n250 AUTH LOGIN PLAIN\r\n");else break;}}catch(IOException){}});
  try{
   var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"RegistrationEmail:Host","127.0.0.1"},{"RegistrationEmail:Port",port.ToString()},{"RegistrationEmail:Username","negative-test-only"},{"RegistrationEmail:Password","negative-test-only"},{"RegistrationEmail:From","sender@example.invalid"}}).Build();
   using var message=new MailMessage("sender@example.invalid","recipient@example.invalid","Negative TLS test","Must not be transmitted");var error=await Assert.ThrowsAsync<ResourceFailure>(()=>new SmtpEmailTransport(config).SendAsync(message,timeout.Token));Assert.Equal(503,error.Status);await peer.WaitAsync(timeout.Token);Assert.Contains("EHLO",commands);Assert.DoesNotContain("AUTH",commands);Assert.DoesNotContain("MAIL",commands);Assert.DoesNotContain("DATA",commands);
   config["RegistrationEmail:Port"]="465";Assert.False(new SmtpEmailTransport(config).IsConfigured);
  }finally{listener.Stop();}
 }
 [Theory][InlineData("http://example.invalid")][InlineData("https://example.invalid/path")][InlineData("https://user:password@example.invalid")][InlineData("https://example.invalid/?redirect=bad")]
 public void UnsafePublicOriginAndRecipientListsFailClosed(string origin)
 {
  var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"RegistrationEmail:PublicOrigin",origin}}).Build();Assert.False(EmailPublicOrigin.Valid(config));Assert.False(SmtpEmailTransport.Mailbox("one@example.invalid,two@example.invalid"));Assert.False(SmtpEmailTransport.Mailbox("one@example.invalid\r\nBcc:two@example.invalid"));
 }
 [Fact] public async Task ProviderFailure_DoesNotEnumerateRecoveryOrActivateRegistration()
 {
  var mail=new RefusedMail();using var f=Fixture(mail);Configure(f);var account=await f.Account();await Confirm(f,account);using var c=f.Client();await RefreshCsrfAsync(c);
  var known=await c.PostAsJsonAsync("/api/auth/forgot-password",new{email=account.Email});var unknown=await c.PostAsJsonAsync("/api/auth/forgot-password",new{email="absent@example.invalid"});Assert.Equal(HttpStatusCode.Accepted,known.StatusCode);Assert.Equal(await known.Content.ReadAsStringAsync(),await unknown.Content.ReadAsStringAsync());
  var password=account.Password;var address="pending-"+Guid.NewGuid().ToString("N")+"@example.invalid";
  var response=await c.PostAsJsonAsync("/api/auth/register",new{name="Pending mail test",phone="0790000000",email=address,password,confirmPassword=password,terms=true});Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);Assert.DoesNotContain("accepted-by-smtp",await response.Content.ReadAsStringAsync());
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var pending=await db.Users.AsNoTracking().SingleAsync(u=>u.Email==address);Assert.False(pending.EmailConfirmed);Assert.False(await db.UserRoles.AnyAsync(r=>r.UserId==pending.Id));
  var resend=await c.PostAsJsonAsync("/api/auth/resend-confirmation",new{email=address});Assert.Equal(HttpStatusCode.Accepted,resend.StatusCode);Assert.Equal(3,mail.Attempts);
  var proven=await c.PostAsJsonAsync("/api/auth/resend-confirmation",new{email=address,currentPassword=password});Assert.Equal(HttpStatusCode.ServiceUnavailable,proven.StatusCode);Assert.Equal(4,mail.Attempts);Assert.DoesNotContain("accepted-by-smtp",await proven.Content.ReadAsStringAsync());
 }
 [Fact] public async Task NotificationAndEncryptedOutboxCommitTogether_FailureIsNotResent()
 {
  var mail=new RefusedMail();using var f=Fixture(mail);Configure(f);var account=await f.Account();await Confirm(f,account);
  using(var scope=f.Factory.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();db.Add(new UserNotification{Id=Guid.NewGuid(),OwnerId=account.Id,Title="Private test title",Message="Private test content",Version=Guid.NewGuid(),CreatedAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync();
   var staged=await db.DeliveryOutbox.SingleAsync();Assert.Equal("notification-pending",staged.State);Assert.DoesNotContain("Private",Encoding.UTF8.GetString(staged.ProtectedPayload));
   var delivery=scope.ServiceProvider.GetRequiredService<NotificationEmailDelivery>();Assert.Equal(0,await delivery.Dispatch(default));Assert.Equal(1,mail.Attempts);Assert.Equal(0,await delivery.Dispatch(default));Assert.Equal(1,mail.Attempts);
   var result=await db.DeliveryOutbox.SingleAsync(r=>r.Channel=="email-notification-v1");Assert.Equal("delivery-unconfirmed",result.State);Assert.Equal(1,result.Attempts);Assert.Null(result.SentAt);
  }
 }
 [Fact] public async Task NotificationOutboxRollsBackWithBusinessTransaction_AndNeverBackfills()
 {
  var mail=new RefusedMail();using var f=Fixture(mail);Configure(f);var account=await f.Account();
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();await using var tx=await db.Database.BeginTransactionAsync();db.Add(new UserNotification{Id=Guid.NewGuid(),OwnerId=account.Id,Title="Rollback",Message="Not committed",Version=Guid.NewGuid(),CreatedAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync();Assert.Equal(1,await db.DeliveryOutbox.CountAsync());await tx.RollbackAsync();}
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Empty(await db.DeliveryOutbox.ToListAsync());Assert.Equal(0,await scope.ServiceProvider.GetRequiredService<NotificationEmailDelivery>().Dispatch(default));Assert.Equal(0,mail.Attempts);}
 }
 [Fact] public async Task OrganizationEmailRequiresOptInCategoryAndCurrentBranchScope()
 {
  var mail=new RefusedMail();using var f=Fixture(mail);Configure(f);var account=await f.Account("Organization");await Confirm(f,account);var ids=await UserPortalSqlIntegrationTests.Catalog(f);
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var member=new OrganizationMembership{Id=Guid.NewGuid(),OrganizationId=ids.org,UserId=account.Id,Active=true,NotifyEmail=false,Version=Guid.NewGuid()};db.Add(member);await db.SaveChangesAsync();
  async Task Notice(Guid? branch){db.Add(new OrganizationNotification{Id=Guid.NewGuid(),OrganizationId=ids.org,BranchId=branch,CreatedById=account.Id,Type="booking",Title="Test",Message="Private",CreatedAt=DateTimeOffset.UtcNow,Version=Guid.NewGuid()});await db.SaveChangesAsync();await scope.ServiceProvider.GetRequiredService<NotificationEmailDelivery>().Dispatch(default);}
  await Notice(null);Assert.Equal(0,mail.Attempts);member.NotifyEmail=true;await db.SaveChangesAsync();await Notice(ids.branch);Assert.Equal(0,mail.Attempts);member.AllBranches=true;member.NotifyBookings=false;await db.SaveChangesAsync();await Notice(ids.branch);Assert.Equal(0,mail.Attempts);member.NotifyBookings=true;await db.SaveChangesAsync();await Notice(ids.branch);Assert.Equal(1,mail.Attempts);
 }
}
