using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Infrastructure.Payments;
namespace Wusool.IntegrationTests;
public sealed class StripeSdkContractTests
{
 sealed class SdkHandler:HttpMessageHandler
 {
  public int Posts;protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct){Assert.Equal("api.stripe.com",r.RequestUri!.Host);if(r.Method==HttpMethod.Get){Assert.Equal("/v1/account",r.RequestUri.AbsolutePath);return Json("{\"id\":\"acct_contract\",\"object\":\"account\"}");}Assert.Equal("/v1/checkout/sessions",r.RequestUri.AbsolutePath);Posts++;Assert.Equal("wusool-stripe-11111111111111111111111111111111",r.Headers.GetValues("Idempotency-Key").Single());var body=Uri.UnescapeDataString(await r.Content!.ReadAsStringAsync(ct));Assert.Contains("allowed_payment_method_types[0]=card",body);Assert.Contains("line_items[0][price_data][unit_amount]=1000",body);Assert.Contains("client_reference_id=11111111111111111111111111111111",body);return Json("{\"id\":\"cs_test_contract\",\"object\":\"checkout.session\",\"livemode\":false,\"status\":\"open\",\"payment_status\":\"unpaid\",\"mode\":\"payment\",\"url\":\"https://checkout.stripe.com/c/pay/contract\"}");}
  static HttpResponseMessage Json(string body)=>new(HttpStatusCode.OK){Content=new StringContent(body,Encoding.UTF8,"application/json")};
 }
 [Fact]public async Task OfficialSdk_CreatesDocumentedCheckout_WithIdempotencyAndCardFilter(){using var f=new ProfileSqliteFixture(accounts:true);var config=f.Factory.Services.GetRequiredService<IConfiguration>();foreach(var p in new Dictionary<string,string>{{"Enabled","true"},{"Mode","Sandbox"},{"SecretKey","sk_test_contract_not_real"},{"PublishableKey","pk_test_contract_not_real"},{"WebhookSecret","whsec_contract_not_real"},{"AccountId","acct_contract"},{"PublicOrigin","https://localhost:7168"}})config["Stripe:"+p.Key]=p.Value;var handler=new SdkHandler();using var http=new HttpClient(handler);var gateway=new StripeSandboxGateway(f.Factory.Services.GetRequiredService<StripeSandboxSettings>(),http);var session=await gateway.CreateAsync(new(Guid.Parse("11111111-1111-1111-1111-111111111111"),Guid.NewGuid(),Guid.NewGuid(),"TEST ONLY","usd",1000,"https://localhost:7168",DateTimeOffset.UtcNow),default);Assert.Equal("cs_test_contract",session.Id);Assert.False(session.Live);Assert.Equal(1,handler.Posts);}
}
