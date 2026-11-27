using Stripe;
using Stripe.Checkout;
using Wusool.Application.Catalog;
namespace Wusool.Infrastructure.Payments;
public sealed record StripeCheckoutSpec(Guid PaymentId,Guid InvoiceId,Guid OrganizationId,string Name,string Currency,long Amount,string Origin,DateTimeOffset CreatedAt);
public sealed record StripeSessionSnapshot(string Id,string? Url,string Status,string PaymentStatus,bool Live,string Mode,string? Currency,long? Amount,string? Reference,string? PaymentIntentId,Dictionary<string,string> Metadata,string AccountId);
public interface IStripeSandboxGateway
{
 Task<StripeSessionSnapshot> CreateAsync(StripeCheckoutSpec spec,CancellationToken ct);
 Task<StripeSessionSnapshot> RetrieveAsync(string id,CancellationToken ct);
 // Ends an unpaid Checkout Session at Stripe so it can no longer be paid.
 Task<StripeSessionSnapshot> ExpireAsync(string id,CancellationToken ct)=>throw new NotSupportedException("Session expiry is not supported by this gateway.");
}
public sealed class StripeSandboxGateway(StripeSandboxSettings settings,HttpClient http):IStripeSandboxGateway
{
 StripeClient Client()=>new(new StripeClientOptions{ApiKey=settings.SecretKey,HttpClient=new SystemNetHttpClient(http,maxNetworkRetries:0)});
 async Task<(StripeClient,string)> Verified(CancellationToken ct){settings.Require();var client=Client();var account=await client.RequestAsync<Account>(HttpMethod.Get,"/v1/account",null,null,ct);if(account.Id!=settings.AccountId)throw new ResourceFailure(503,"STRIPE_ACCOUNT_MISMATCH","Configured Stripe sandbox account does not match the API credential.");return(client,account.Id);}
 public async Task VerifyAccountAsync(CancellationToken ct){_=await Verified(ct);}
 static StripeSessionSnapshot Map(Session s,string account)=>new(s.Id,s.Url,s.Status,s.PaymentStatus,s.Livemode,s.Mode,s.Currency,s.AmountTotal,s.ClientReferenceId,s.PaymentIntentId,s.Metadata??[],account);
 public async Task<StripeSessionSnapshot> CreateAsync(StripeCheckoutSpec s,CancellationToken ct){var(c,a)=await Verified(ct);var options=new SessionCreateOptions{Mode="payment",AllowedPaymentMethodTypes=["card"],ClientReferenceId=s.PaymentId.ToString("N"),SuccessUrl=s.Origin+"/org/html/payment-success.html?payment="+s.PaymentId,CancelUrl=s.Origin+"/org/html/payment-failed.html?payment="+s.PaymentId,ExpiresAt=s.CreatedAt.AddHours(1).UtcDateTime,Metadata=new(){{"wusool_payment",s.PaymentId.ToString("N")},{"wusool_invoice",s.InvoiceId.ToString("N")},{"wusool_organization",s.OrganizationId.ToString("N")}},LineItems=[new(){Quantity=1,PriceData=new(){Currency=s.Currency,UnitAmount=s.Amount,ProductData=new(){Name=s.Name}}}]};var value=await new SessionService(c).CreateAsync(options,new RequestOptions{IdempotencyKey="wusool-stripe-"+s.PaymentId.ToString("N")},ct);return Map(value,a);}
 public async Task<StripeSessionSnapshot> RetrieveAsync(string id,CancellationToken ct){var(c,a)=await Verified(ct);return Map(await new SessionService(c).GetAsync(id,cancellationToken:ct),a);}
 public async Task<StripeSessionSnapshot> ExpireAsync(string id,CancellationToken ct){var(c,a)=await Verified(ct);return Map(await new SessionService(c).ExpireAsync(id,cancellationToken:ct),a);}
}
