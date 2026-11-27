using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Billing;
using Wusool.Domain.Catalog;

namespace Wusool.Infrastructure.Persistence;

public sealed class SubscriptionConfiguration:IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> b)
    {
        b.ToTable("Subscriptions",t=>t.HasCheckConstraint("CK_Subscriptions_Dates","([NonExpiring] = 1 AND [EndDate] IS NULL) OR ([NonExpiring] = 0 AND [EndDate] IS NOT NULL AND [EndDate] > [StartDate])"));
        b.HasKey(x=>x.Id); b.Property(x=>x.Origin).HasMaxLength(50); b.Property(x=>x.Status).HasMaxLength(50);
        b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasOne<Organization>().WithMany().HasForeignKey(x=>x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne(x=>x.Entitlements).WithOne().HasForeignKey<SubscriptionEntitlements>(x=>x.SubscriptionId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.OrganizationId,x.Origin}).IsUnique().HasFilter("[Origin] = 'admin-grant'");
        b.HasIndex(x=>new{x.OrganizationId,x.Status,x.UpdatedAt});
    }
}
public sealed class SubscriptionEntitlementsConfiguration:IEntityTypeConfiguration<SubscriptionEntitlements>
{
    public void Configure(EntityTypeBuilder<SubscriptionEntitlements> b)
    {
        b.ToTable("SubscriptionEntitlements",t=>t.HasCheckConstraint("CK_SubscriptionEntitlements_Limits","[Branches] >= 1 AND [OrganizationUsers] >= 1 AND [AiAnalysesPerMonth] >= 0"));
        b.HasKey(x=>x.SubscriptionId);
    }
}
public sealed class SubscriptionGrantHistoryConfiguration:IEntityTypeConfiguration<SubscriptionGrantHistory>
{
    public void Configure(EntityTypeBuilder<SubscriptionGrantHistory> b)
    {
        b.ToTable("SubscriptionGrantHistory");b.HasKey(x=>x.Id);
        b.Property(x=>x.ActorId).HasMaxLength(450);b.Property(x=>x.Reason).HasMaxLength(4000);
        b.HasOne<Subscription>().WithMany().HasForeignKey(x=>x.SubscriptionId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.ActorId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.SubscriptionId,x.At});
    }
}
