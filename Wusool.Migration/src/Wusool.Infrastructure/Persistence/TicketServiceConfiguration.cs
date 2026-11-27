using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Catalog;

namespace Wusool.Infrastructure.Persistence;

public sealed class TicketServiceConfiguration:IEntityTypeConfiguration<TicketService>
{
    public void Configure(EntityTypeBuilder<TicketService> b)
    {
        b.ToTable("TicketServices",t=>{t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_TicketServices_Duration","[DurationMinutes] IS NULL OR [DurationMinutes] BETWEEN 15 AND 120");
            t.HasCheckConstraint("CK_TicketServices_Capacity","[Capacity] IS NULL OR [Capacity] BETWEEN 1 AND 100");
            t.HasCheckConstraint("CK_TicketServices_Buffer","[BufferMinutes] IS NULL OR [BufferMinutes] BETWEEN 0 AND 120");
            t.HasCheckConstraint("CK_TicketServices_Fee","[Fee] IS NULL OR [Fee] >= 0");
        });
        b.HasKey(x=>x.Id);b.HasAlternateKey(x=>new{x.Id,x.BranchId});
        b.Property(x=>x.Name).HasMaxLength(500);b.Property(x=>x.Description).HasMaxLength(10000);b.Property(x=>x.Category).HasMaxLength(200);
        b.Property(x=>x.Status).HasMaxLength(30);b.Property(x=>x.SourceUrl).HasMaxLength(2048);b.Property(x=>x.VerificationStatus).HasMaxLength(30);
        b.Property(x=>x.Currency).HasMaxLength(3).IsUnicode(false);b.Property(x=>x.Fee).HasPrecision(28,10);
        b.Property(x=>x.ConfiguredById).HasMaxLength(450);b.Property(x=>x.VerifiedById).HasMaxLength(450);b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasOne<Branch>().WithMany().HasForeignKey(x=>new{x.BranchId,x.OrganizationId}).HasPrincipalKey(x=>new{x.Id,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.ConfiguredById).OnDelete(DeleteBehavior.NoAction);b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.VerifiedById).OnDelete(DeleteBehavior.NoAction);
        b.HasMany(x=>x.RequiredDocuments).WithOne().HasForeignKey(x=>x.TicketServiceId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.BranchId,x.IsRemoved,x.Active,x.IsPublished});
    }
}
public sealed class TicketRequiredDocumentConfiguration:IEntityTypeConfiguration<TicketRequiredDocument>
{
    public void Configure(EntityTypeBuilder<TicketRequiredDocument> b)
    {b.ToTable("TicketRequiredDocuments");b.HasKey(x=>new{x.TicketServiceId,x.Position});b.Property(x=>x.Name).HasMaxLength(500);}
}
