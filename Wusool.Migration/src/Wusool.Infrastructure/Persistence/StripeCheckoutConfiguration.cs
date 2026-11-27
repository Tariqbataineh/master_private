using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Schema.Billing;
namespace Wusool.Infrastructure.Persistence;
public sealed class StripeCheckoutConfiguration : IEntityTypeConfiguration<StripeCheckoutAttempt>
{
 public void Configure(EntityTypeBuilder<StripeCheckoutAttempt> b){b.ToTable("StripeCheckoutAttempts",t=>t.HasCheckConstraint("CK_StripeCheckout_Period","[PeriodMonths] IN (1,12)"));b.HasKey(x=>x.PaymentId);b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();b.Property(x=>x.ReturnOrigin).HasMaxLength(2048);b.Property(x=>x.SessionId).HasMaxLength(255);b.Property(x=>x.PaymentIntentId).HasMaxLength(255);b.HasIndex(x=>x.SessionId).IsUnique().HasFilter("[SessionId] IS NOT NULL");b.HasIndex(x=>x.PaymentIntentId).IsUnique().HasFilter("[PaymentIntentId] IS NOT NULL");b.HasOne<PaymentTransaction>().WithOne().HasForeignKey<StripeCheckoutAttempt>(x=>x.PaymentId).OnDelete(DeleteBehavior.NoAction);b.HasOne<PlanPrice>().WithMany().HasForeignKey(x=>x.PlanPriceId).OnDelete(DeleteBehavior.NoAction);}
}
