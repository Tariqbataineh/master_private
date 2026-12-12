namespace Wusool.Application.Billing;
public sealed record StripeCheckoutLink(Guid PaymentId,string Url);
public sealed record StripePaymentStatus(Guid PaymentId,string State,string Currency,decimal Amount,bool SubscriptionActive);
public interface IStripeBilling
{
 Task<object> OptionsAsync(string owner,CancellationToken ct);
 Task<StripeCheckoutLink> CheckoutAsync(string owner,Guid priceId,Guid command,CancellationToken ct);
 Task<StripePaymentStatus> StatusAsync(string owner,Guid payment,bool reconcile,CancellationToken ct);
 Task WebhookAsync(string rawBody,string signature,CancellationToken ct);
}
