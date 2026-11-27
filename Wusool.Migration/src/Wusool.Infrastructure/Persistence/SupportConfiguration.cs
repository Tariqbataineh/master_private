using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Communication;

namespace Wusool.Infrastructure.Persistence;

public sealed class SupportConfiguration:IEntityTypeConfiguration<SupportRequest>
{
    public void Configure(EntityTypeBuilder<SupportRequest> b)
    {
        b.ToTable("SupportRequests",t=>{
            t.HasCheckConstraint("CK_SupportRequests_Subject","LEN(LTRIM(RTRIM([Subject]))) BETWEEN 1 AND 120");
            t.HasCheckConstraint("CK_SupportRequests_Description","LEN(LTRIM(RTRIM([Description]))) BETWEEN 1 AND 4000");
        });
        b.Property(x=>x.Priority).HasMaxLength(20);
        b.Property(x=>x.AssignedToUserId).HasMaxLength(450);
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.AssignedToUserId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.AssignedToUserId,x.Status,x.CreatedAt});
        b.ToTable(t=>t.HasCheckConstraint("CK_SupportRequests_Priority", "[Priority] IS NULL OR [Priority] IN (N'Low',N'Medium',N'High',N'Urgent')"));
        b.HasKey(x=>x.Id); b.Property(x=>x.RequesterId).HasMaxLength(450);b.Property(x=>x.Subject).HasMaxLength(120);
        b.Property(x=>x.Description).HasMaxLength(4000);b.Property(x=>x.Status).HasMaxLength(50);b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.RequesterId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.RequesterId,x.CommandId}).IsUnique();b.HasIndex(x=>new{x.RequesterId,x.CreatedAt,x.Id});
    }
}


