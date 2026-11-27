using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Wusool.Infrastructure.Payments;
namespace Wusool.UnitTests;
public sealed class PisContractSecurityTests
{
 const string Payload="{\"groupHeader\":{},\"instructionsInfo\":[{}]}"; // Envelope transport fixture, not a valid operational payment.
 static IConfiguration Config(bool enabled=true)=>new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"PisPaymentGateway:Enabled",enabled.ToString()}}).Build();
 sealed class Signing : IPisRequestSecurity
 {
  public byte[]? Bytes;public Uri? Uri;public HttpMethod? Method;
  public Task<PisSecurityHeaders> AuthorizeAsync(HttpMethod method,Uri uri,ReadOnlyMemory<byte> body,string key,string interaction,CancellationToken ct){Bytes=body.ToArray();Uri=uri;Method=method;return Task.FromResult(new PisSecurityHeaders("TestScheme contract-only","contract-key","contract-signature"));}
 }
 sealed class Handler(HttpStatusCode status=HttpStatusCode.Created):HttpMessageHandler
 {
  public int Calls;public string? Path,Body,Interaction,Key,Authorization;
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){Calls++;Path=request.RequestUri!.AbsolutePath;Body=request.Content is null?null:await request.Content.ReadAsStringAsync(ct);Interaction=request.Headers.GetValues("x-interactions-id").Single();Key=request.Headers.GetValues("x-idempotency-key").Single();Authorization=request.Headers.Authorization!.ToString();Assert.Equal("contract-key",request.Headers.GetValues("x-Gateway-APIKey").Single());Assert.Equal("contract-signature",request.Headers.GetValues("x-jws-signature").Single());return new HttpResponseMessage(status);}
 }
 static HttpClient Client(Handler h,string uri="https://example.invalid/gateway/v0.4.3/")=>new(h){BaseAddress=new Uri(uri)};
 [Fact]public async Task EnabledWithoutSecurityProfile_NeverSends(){var h=new Handler();using var http=Client(h);var c=new PisPaymentGatewayClient(http,Config());await Assert.ThrowsAsync<InvalidOperationException>(()=>c.InitiateAsync(Payload,"key-1","interaction-1"));Assert.Equal(0,h.Calls);}
 [Fact]public async Task DisabledEvenWithSigner_NeverSends(){var h=new Handler();using var http=Client(h);await Assert.ThrowsAsync<InvalidOperationException>(()=>new PisPaymentGatewayClient(http,Config(false),new Signing()).InitiateAsync(Payload,"key-1","interaction-1"));Assert.Equal(0,h.Calls);}
 [Fact]public async Task ExactDocumentedInitiation_BytesHeadersAndPath(){var h=new Handler();using var http=Client(h);var signer=new Signing();using var r=await new PisPaymentGatewayClient(http,Config(),signer).InitiateAsync(Payload,"stable-command","interaction-1");Assert.Equal(HttpStatusCode.Created,r.StatusCode);Assert.Equal("/gateway/v0.4.3/PIS/initiation",h.Path);Assert.Equal(Payload,h.Body);Assert.Equal(Encoding.UTF8.GetBytes(Payload),signer.Bytes);Assert.Equal("stable-command",h.Key);Assert.Equal("interaction-1",h.Interaction);Assert.Equal("TestScheme contract-only",h.Authorization);Assert.Equal(1,h.Calls);}
 [Fact]public async Task StatusUsesExactInstructionGet_NoBody(){var h=new Handler(HttpStatusCode.OK);using var http=Client(h);using var r=await new PisPaymentGatewayClient(http,Config(),new Signing()).GetInstructionAsync("message-1","instruction-1","key-1","interaction-1");Assert.Equal("/gateway/v0.4.3/PIS/initiation/message-1/instruction-1",h.Path);Assert.Null(h.Body);}
 [Theory][InlineData("../other")][InlineData("a%2fb")][InlineData("a\r\nx: y")][InlineData("")]
 public async Task InvalidIdentifier_NeverSends(string id){var h=new Handler();using var http=Client(h);await Assert.ThrowsAsync<ArgumentException>(()=>new PisPaymentGatewayClient(http,Config(),new Signing()).GetInstructionAsync(id,"instruction-1","key-1","interaction-1"));Assert.Equal(0,h.Calls);}
 [Theory][InlineData("http://example.invalid/")][InlineData("https://example.invalid/root")][InlineData("https://user:pass@example.invalid/")]
 public async Task UnsafeBaseUri_NeverSends(string uri){var h=new Handler();using var http=Client(h,uri);await Assert.ThrowsAsync<InvalidOperationException>(()=>new PisPaymentGatewayClient(http,Config(),new Signing()).InitiateAsync(Payload,"key-1","interaction-1"));Assert.Equal(0,h.Calls);}
 [Fact]public async Task RedirectRejected_NoRetry(){var h=new Handler(HttpStatusCode.TemporaryRedirect);using var http=Client(h);await Assert.ThrowsAsync<HttpRequestException>(()=>new PisPaymentGatewayClient(http,Config(),new Signing()).InitiateAsync(Payload,"key-1","interaction-1"));Assert.Equal(1,h.Calls);}
 [Fact]public async Task UnavailableRemainsFailure_NoRetryOrSuccess(){var h=new Handler(HttpStatusCode.ServiceUnavailable);using var http=Client(h);using var r=await new PisPaymentGatewayClient(http,Config(),new Signing()).InitiateAsync(Payload,"key-1","interaction-1");Assert.Equal(HttpStatusCode.ServiceUnavailable,r.StatusCode);Assert.False(r.IsSuccessStatusCode);Assert.Equal(1,h.Calls);}
 [Theory][InlineData("{}")][InlineData("{\"groupHeader\":{},\"instructionsInfo\":[]}")][InlineData("{\"groupHeader\":{},\"instructionsInfo\":[{}],\"userId\":\"forged\"}")]
 public async Task InvalidEnvelope_NeverSends(string json){var h=new Handler();using var http=Client(h);await Assert.ThrowsAsync<ArgumentException>(()=>new PisPaymentGatewayClient(http,Config(),new Signing()).InitiateAsync(json,"key-1","interaction-1"));Assert.Equal(0,h.Calls);}
}
