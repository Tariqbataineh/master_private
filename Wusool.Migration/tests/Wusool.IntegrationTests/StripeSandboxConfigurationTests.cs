using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Wusool.Infrastructure.Payments;
namespace Wusool.IntegrationTests;
public sealed class StripeSandboxConfigurationTests
{
 sealed class DevelopmentEnvironment:IHostEnvironment{public string EnvironmentName{get;set;}="Development";public string ApplicationName{get;set;}="StripeConfigTests";public string ContentRootPath{get;set;}=AppContext.BaseDirectory;public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider{get;set;}=new Microsoft.Extensions.FileProviders.NullFileProvider();}
 [Fact]public async Task InspectLocalConfiguration_OptionalReadOnlySandboxConnectivity()
 {
  var config=new ConfigurationBuilder().AddUserSecrets<Program>().AddEnvironmentVariables().Build();var settings=new StripeSandboxSettings(config,new DevelopmentEnvironment());bool checkedAccount=false;
  if(settings.Ready&&Environment.GetEnvironmentVariable("WUSOOL_STRIPE_CONNECTIVITY")=="approved-read-only-account") {using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(30)};await new StripeSandboxGateway(settings,http).VerifyAccountAsync(default);checkedAccount=true;}
  var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null&&!File.Exists(Path.Combine(d.FullName,"Wusool.slnx")))d=d.Parent;var directory=Path.Combine(d!.FullName,"artifacts/stripe-sandbox");Directory.CreateDirectory(directory);
  await File.WriteAllTextAsync(Path.Combine(directory,"configuration.json"),JsonSerializer.Serialize(new{sdkApiVersion=Stripe.StripeConfiguration.ApiVersion,enabled=config.GetValue<bool>("Stripe:Enabled"),sandboxMode=config["Stripe:Mode"]=="Sandbox",testSecretPresent=config["Stripe:SecretKey"]?.StartsWith("sk_test_")==true,testPublishablePresent=config["Stripe:PublishableKey"]?.StartsWith("pk_test_")==true,webhookSecretPresent=config["Stripe:WebhookSecret"]?.StartsWith("whsec_")==true,accountConfigured=config["Stripe:AccountId"]?.StartsWith("acct_")==true,ready=settings.Ready,realReadOnlyAccountVerified=checkedAccount,financialTransactionSubmitted=false,databaseOpened=false},new JsonSerializerOptions{WriteIndented=true}));
 }
 [Fact]public void OriginalDatabase_IsRejectedBeforeAnyConnection(){var options=new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<Wusool.Infrastructure.Persistence.WusoolDbContext>();Microsoft.EntityFrameworkCore.SqlServerDbContextOptionsExtensions.UseSqlServer(options,"Server=.;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True");using var db=new Wusool.Infrastructure.Persistence.WusoolDbContext(options.Options);var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Stripe:IsolatedDatabase","Wusool_Dev"}}).Build();Assert.Throws<Wusool.Application.Catalog.ResourceFailure>(()=>new StripeBillingDatabaseGuard(db,config,new DevelopmentEnvironment{EnvironmentName="Production"},new StripeSandboxSettings(config,new DevelopmentEnvironment())).Require());}
 [Theory][InlineData("Stripe:SecretKey","sk_live_not_real")][InlineData("Stripe:Mode","Live")][InlineData("Stripe:PublicOrigin","http://localhost:7168")]
 public void LiveOrInsecureConfiguration_IsRejected(string key,string value){var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Stripe:Enabled","true"},{"Stripe:Mode","Sandbox"},{"Stripe:SecretKey","sk_test_contract"},{"Stripe:PublishableKey","pk_test_contract"},{"Stripe:WebhookSecret","whsec_contract"},{"Stripe:AccountId","acct_contract"},{"Stripe:PublicOrigin","https://localhost:7168"}}).Build();config[key]=value;Assert.False(new StripeSandboxSettings(config,new DevelopmentEnvironment()).Ready);}
}
