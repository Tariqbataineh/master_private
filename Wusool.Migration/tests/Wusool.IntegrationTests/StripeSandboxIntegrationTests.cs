using System.Net;

using System.Net.Http.Json;

using System.Security.Cryptography;

using System.Text;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.Configuration;

using Microsoft.Extensions.DependencyInjection;

using Microsoft.Extensions.DependencyInjection.Extensions;

using Wusool.Application.Billing;

using Wusool.Domain.Schema.Billing;

using Wusool.Infrastructure.Payments;

using Wusool.Infrastructure.Persistence;

using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

public sealed class StripeSandboxIntegrationTests
{
 internal sealed class IsolatedGuard(WusoolDbContext db):IStripeBillingDatabaseGuard{public void Require(){if(!db.Database.IsSqlite())throw new InvalidOperationException("Test guard is SQLite only.");
}}
 internal sealed class Gateway:IStripeSandboxGateway
 {
  public int Creates,Reads;
public bool Throw,WrongAmount;
public bool Live {get;
set;
}public string State="unpaid",Status="open";
public StripeSessionSnapshot? Snapshot;

  public Task<StripeSessionSnapshot> CreateAsync(StripeCheckoutSpec s,CancellationToken ct){if(Throw)throw new HttpRequestException("Isolated test provider failure");
Creates++;
Snapshot=new("cs_test_"+s.PaymentId.ToString("N"),"https://checkout.stripe.com/c/pay/contract",Status,State,false,"payment",s.Currency,s.Amount,s.PaymentId.ToString("N"),null,new(){{"wusool_payment",s.PaymentId.ToString("N")},{"wusool_invoice",s.InvoiceId.ToString("N")},{"wusool_organization",s.OrganizationId.ToString("N")}},"acct_contract");
return Task.FromResult(Snapshot);
}
  public Task<StripeSessionSnapshot> RetrieveAsync(string id,CancellationToken ct){Reads++;
if(Throw)throw new HttpRequestException("Isolated test provider failure");
return Task.FromResult(Snapshot! with{Status=Status,PaymentStatus=State,Live=Live,Amount=Snapshot!.Amount+(WrongAmount?1:0),PaymentIntentId=State=="paid"?"pi_contract":null});
}
 }
 static ProfileSqliteFixture Fixture(Gateway gateway,int? port=null)=>new(hostingPort:port,customize:s=>{s.RemoveAll<IStripeSandboxGateway>();
s.AddSingleton<IStripeSandboxGateway>(gateway);
s.RemoveAll<IStripeBillingDatabaseGuard>();
s.AddScoped<IStripeBillingDatabaseGuard,IsolatedGuard>();
},accounts:true);

 static void Config(ProfileSqliteFixture f){var c=f.Factory.Services.GetRequiredService<IConfiguration>();
c["Stripe:Enabled"]="true";
c["Stripe:Mode"]="Sandbox";
c["Stripe:SecretKey"]="sk_test_contract_not_real";
c["Stripe:PublishableKey"]="pk_test_contract_not_real";
c["Stripe:WebhookSecret"]="whsec_contract_not_real";
c["Stripe:AccountId"]="acct_contract";
c["Stripe:PublicOrigin"]="https://localhost:7168";
}
 internal static async Task<Guid> Plan(ProfileSqliteFixture f){using var scope=f.Factory.Services.CreateScope();
var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
var plan=new SubscriptionPlan{Name="TEST ONLY Subscription",Code="TEST-"+Guid.NewGuid().ToString("N"),Enabled=true,CreatedAt=DateTimeOffset.UtcNow,UpdatedAt=DateTimeOffset.UtcNow};
var price=new PlanPrice{PlanId=plan.Id,Currency="USD",Amount=10,BillingCycle="monthly",CreatedAt=DateTimeOffset.UtcNow,UpdatedAt=DateTimeOffset.UtcNow};
db.Add(plan);
db.Add(price);
foreach(var code in new[]{"branches","organizationUsers","aiAnalysesPerMonth","serviceManagement","bookingManagement","queueManagement","accessibilityEvidence","reporting","auditHistory"})db.Add(new PlanEntitlement{PlanId=plan.Id,Code=code,Enabled=true,Limit=code=="branches"?10:code=="organizationUsers"?10:code=="aiAnalysesPerMonth"?100:null,CreatedAt=DateTimeOffset.UtcNow,UpdatedAt=DateTimeOffset.UtcNow});
await db.SaveChangesAsync();
return price.Id;
}
 static string EventBody(Gateway g,string id="evt_contract",bool live=false)=>JsonSerializer.Serialize(new{id, @object="event",api_version=Stripe.StripeConfiguration.ApiVersion,type="checkout.session.completed",livemode=live,data=new{@object=new{id=g.Snapshot!.Id,@object="checkout.session",livemode=false}}});

 static async Task<HttpResponseMessage> Event(HttpClient c,string body,bool valid=true){var stamp=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
var bytes=HMACSHA256.HashData(Encoding.UTF8.GetBytes("whsec_contract_not_real"),Encoding.UTF8.GetBytes(stamp+"."+body));
using var r=new HttpRequestMessage(HttpMethod.Post,"/payments/stripe/webhook"){Content=new StringContent(body,Encoding.UTF8,"application/json")};
r.Headers.Add("Stripe-Signature",$"t={stamp},v1="+(valid?Convert.ToHexString(bytes).ToLowerInvariant():"bad"));
return await c.SendAsync(r);
}
 const string Checkout="/org/actions/billing/stripe/checkout";

 [Fact]public async Task Checkout_SignedWebhook_Duplicate_AndSqlActivation(){var g=new Gateway();
using var f=Fixture(g);
Config(f);
var setup=await ManagementIntegrationTests.Setup(f);
setup.admin.Dispose();
var price=await Plan(f);
using var org=f.Client();
await LoginAsync(org,setup.representative,"Organization");
await RefreshCsrfAsync(org);
var command=Guid.NewGuid();
var first=await org.PostAsJsonAsync(Checkout,new{priceId=price,commandId=command});
Assert.Equal(HttpStatusCode.OK,first.StatusCode);
Assert.Equal(HttpStatusCode.OK,(await org.PostAsJsonAsync(Checkout,new{priceId=price,commandId=command})).StatusCode);
Assert.Equal(1,g.Creates);
using var dbscope=f.Factory.Services.CreateScope();
var db=dbscope.ServiceProvider.GetRequiredService<WusoolDbContext>();
Assert.Equal("pending",(await db.Set<PaymentTransaction>().AsNoTracking().SingleAsync()).State);
Assert.False(await db.Set<Wusool.Domain.Billing.Subscription>().AnyAsync(s=>s.Origin=="stripe-sandbox"&&s.Status=="active"));
g.State="paid";
g.Status="complete";
using var anonymous=f.Client();
var body=EventBody(g);
Assert.Equal(HttpStatusCode.OK,(await Event(anonymous,body)).StatusCode);
Assert.Equal(HttpStatusCode.OK,(await Event(anonymous,body)).StatusCode);
db.ChangeTracker.Clear();
Assert.Equal("succeeded",(await db.Set<PaymentTransaction>().SingleAsync()).State);
Assert.Equal(1,await db.Set<PaymentProviderEvent>().CountAsync());
Assert.Equal("paid",(await db.Set<Invoice>().SingleAsync()).State);
var sub=await db.Set<Wusool.Domain.Billing.Subscription>().SingleAsync(s=>s.Origin=="stripe-sandbox");
Assert.Equal("active",sub.Status);
Assert.True(sub.EndDate>sub.StartDate);
Assert.Equal(HttpStatusCode.OK,(await org.PostAsJsonAsync($"/org/actions/billing/stripe/payments/{command}/verify",new{})).StatusCode);
Assert.Equal(1,await db.Set<StripeCheckoutAttempt>().CountAsync());
}
 [Theory][InlineData("signature")][InlineData("amount")][InlineData("live")][InlineData("account")][InlineData("currency")]
 public async Task ForgedOrMismatchedPayments_NeverActivate(string bad){var g=new Gateway();
using var f=Fixture(g);
Config(f);
var setup=await ManagementIntegrationTests.Setup(f);
setup.admin.Dispose();
var price=await Plan(f);
using var org=f.Client();
await LoginAsync(org,setup.representative,"Organization");
await RefreshCsrfAsync(org);
Assert.Equal(HttpStatusCode.OK,(await org.PostAsJsonAsync(Checkout,new{priceId=price,commandId=Guid.NewGuid()})).StatusCode);
g.State="paid";
g.Status="complete";
g.WrongAmount=bad=="amount";
if(bad=="account")g.Snapshot=g.Snapshot! with{AccountId="acct_foreign"};
if(bad=="currency")g.Snapshot=g.Snapshot! with{Currency="eur"};
using var anon=f.Client();
Assert.Equal(HttpStatusCode.BadRequest,(await Event(anon,EventBody(g,live:bad=="live"),bad!="signature")).StatusCode);
using var scope=f.Factory.Services.CreateScope();
var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
Assert.Equal("pending",(await db.Set<PaymentTransaction>().SingleAsync()).State);
Assert.False(await db.Set<Wusool.Domain.Billing.Subscription>().AnyAsync(s=>s.Origin=="stripe-sandbox"&&s.Status=="active"));
}
 [Fact]public async Task UnpaidOrDeclinedReturn_NeverActivates(){var g=new Gateway();
using var f=Fixture(g);
Config(f);
var setup=await ManagementIntegrationTests.Setup(f);
setup.admin.Dispose();
var price=await Plan(f);
using var org=f.Client();
await LoginAsync(org,setup.representative,"Organization");
await RefreshCsrfAsync(org);
var id=Guid.NewGuid();
Assert.Equal(HttpStatusCode.OK,(await org.PostAsJsonAsync(Checkout,new{priceId=price,commandId=id})).StatusCode);
using var anon=f.Client();
Assert.Equal(HttpStatusCode.OK,(await Event(anon,EventBody(g))).StatusCode);
var r=await org.GetFromJsonAsync<JsonElement>($"/org/actions/billing/stripe/payments/{id}");
Assert.Equal("pending",r.GetProperty("state").GetString());
Assert.False(r.GetProperty("subscriptionActive").GetBoolean());
}
 [Fact]public async Task Authorization_Csrf_MassAssignment_ApiFailure_AndStableRetry(){var g=new Gateway();
using var f=Fixture(g);
Config(f);
var setup=await ManagementIntegrationTests.Setup(f);
setup.admin.Dispose();
var price=await Plan(f);
using var org=f.Client();
await LoginAsync(org,setup.representative,"Organization");
var id=Guid.NewGuid();
Assert.Equal(HttpStatusCode.BadRequest,(await org.PostAsJsonAsync(Checkout,new{priceId=price,commandId=id})).StatusCode);
await RefreshCsrfAsync(org);
Assert.Equal(HttpStatusCode.BadRequest,(await org.PostAsJsonAsync(Checkout,new{priceId=price,commandId=id,amount=1,organizationId=setup.org})).StatusCode);
g.Throw=true;
Assert.Equal(HttpStatusCode.ServiceUnavailable,(await org.PostAsJsonAsync(Checkout,new{priceId=price,commandId=id})).StatusCode);
g.Throw=false;
Assert.Equal(HttpStatusCode.OK,(await org.PostAsJsonAsync(Checkout,new{priceId=price,commandId=id})).StatusCode);
var foreignSetup=await ManagementIntegrationTests.Setup(f);foreignSetup.admin.Dispose();var other=foreignSetup.representative;
using var stranger=f.Client();
await LoginAsync(stranger,other,"Organization");
await RefreshCsrfAsync(stranger);
Assert.Equal(HttpStatusCode.Forbidden,(await stranger.PostAsJsonAsync(Checkout,new{priceId=price,commandId=id})).StatusCode);
Assert.Equal(HttpStatusCode.NotFound,(await stranger.GetAsync($"/org/actions/billing/stripe/payments/{id}")).StatusCode);
using var scope=f.Factory.Services.CreateScope();
Assert.Equal(1,await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().Set<PaymentTransaction>().CountAsync());
}
 [Fact]public async Task MissingCredentials_FailBeforePersistence(){var g=new Gateway();
using var f=Fixture(g);
Config(f);
f.Factory.Services.GetRequiredService<IConfiguration>()["Stripe:SecretKey"]="";
var missingSetup=await ManagementIntegrationTests.Setup(f);missingSetup.admin.Dispose();var user=missingSetup.representative;
using var c=f.Client();
await LoginAsync(c,user,"Organization");
await RefreshCsrfAsync(c);
Assert.Equal(HttpStatusCode.ServiceUnavailable,(await c.PostAsJsonAsync(Checkout,new{priceId=Guid.NewGuid(),commandId=Guid.NewGuid()})).StatusCode);
Assert.Equal(0,g.Creates);
}
 [Theory][InlineData("USD",10.25,1025)][InlineData("JOD",10.25,10250)][InlineData("JPY",10,10)]public void CurrencyMinorUnits(string currency,decimal value,long expected)=>Assert.Equal(expected,StripeBilling.MinorUnits(value,currency));

 [Fact]public async Task OriginalSubscriptionRazorControls_CreateOnlyPendingCheckout()
 {
  var g=new Gateway();using var f=Fixture(g,7268);Config(f);var setup=await ManagementIntegrationTests.Setup(f);setup.admin.Dispose();var price=await Plan(f);
  var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null&&!File.Exists(Path.Combine(d.FullName,"Wusool.slnx")))d=d.Parent;
  var start=new System.Diagnostics.ProcessStartInfo("node"){WorkingDirectory=d!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("artifacts/stripe-sandbox/ui.cjs");using var p=System.Diagnostics.Process.Start(start)!;await p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{email=setup.representative.Email,password=setup.representative.Password,price}));p.StandardInput.Close();var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(90));try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited){p.Kill(true);await p.WaitForExitAsync();}}_=await stdout;_=await stderr;Assert.Equal(0,p.ExitCode);using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal("pending",(await db.Set<PaymentTransaction>().SingleAsync()).State);Assert.False(await db.Set<Wusool.Domain.Billing.Subscription>().AnyAsync(s=>s.Origin=="stripe-sandbox"&&s.Status=="active"));
 }

 [Fact]public async Task ResumedCheckout_RevalidatesProviderAccountAndInvoice()
 {
  var g=new Gateway();using var f=Fixture(g);Config(f);var setup=await ManagementIntegrationTests.Setup(f);setup.admin.Dispose();var price=await Plan(f);using var org=f.Client();await LoginAsync(org,setup.representative,"Organization");await RefreshCsrfAsync(org);var id=Guid.NewGuid();Assert.Equal(HttpStatusCode.OK,(await org.PostAsJsonAsync(Checkout,new{priceId=price,commandId=id})).StatusCode);g.Snapshot=g.Snapshot! with{AccountId="acct_foreign"};Assert.Equal(HttpStatusCode.BadRequest,(await org.PostAsJsonAsync(Checkout,new{priceId=price,commandId=id})).StatusCode);Assert.Equal(1,g.Creates);
 }

}

