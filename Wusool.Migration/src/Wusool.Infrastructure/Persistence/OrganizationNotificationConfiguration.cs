using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;

namespace Wusool.Infrastructure.Persistence;

public sealed class OrganizationNotificationConfiguration:IEntityTypeConfiguration<OrganizationNotification>
{
    public void Configure(EntityTypeBuilder<OrganizationNotification> b)
    {
        b.ToTable("OrganizationNotifications");b.HasKey(x=>x.Id);b.Property(x=>x.CreatedById).HasMaxLength(450);b.Property(x=>x.Type).HasMaxLength(50);b.Property(x=>x.Title).HasMaxLength(500);b.Property(x=>x.Message).HasMaxLength(10000);b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasOne<Organization>().WithMany().HasForeignKey(x=>x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Branch>().WithMany().HasForeignKey(x=>new{x.BranchId,x.OrganizationId}).HasPrincipalKey(x=>new{x.Id,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.CreatedById).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.OrganizationId,x.IsDeleted,x.CreatedAt,x.Id});
    }
}
