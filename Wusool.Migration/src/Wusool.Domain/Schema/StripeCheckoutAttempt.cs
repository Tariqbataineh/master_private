namespace Wusool.Domain.Schema.Billing;
public sealed class StripeCheckoutAttempt
{
 public Guid PaymentId { get; set; }
 public Guid PlanPriceId { get; set; }
 public int PeriodMonths { get; set; }
 public string ReturnOrigin { get; set; } = "";
 public string? SessionId { get; set; }
 public string? PaymentIntentId { get; set; }
 public DateTimeOffset CreatedAt { get; set; }
 public Guid Version { get; set; } = Guid.NewGuid();
}
