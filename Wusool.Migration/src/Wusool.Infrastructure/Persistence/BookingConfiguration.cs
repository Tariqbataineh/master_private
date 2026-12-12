using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Bookings;
using Wusool.Domain.Catalog;

namespace Wusool.Infrastructure.Persistence;

public sealed class BookingConfiguration:IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> b)
    {
        b.ToTable("Bookings",t=>{t.HasCheckConstraint("CK_Bookings_Period","[EndsAt] > [StartsAt]");t.HasCheckConstraint("CK_Bookings_Duration","[DurationMinutes] BETWEEN 15 AND 120 AND [BufferMinutes] BETWEEN 0 AND 120");t.HasCheckConstraint("CK_Bookings_Status","[Status] IN ('pending','confirmed','in-progress','completed','cancelled','no-show','waitlisted')");});b.HasKey(x=>x.Id);
        b.Property(x=>x.UserId).HasMaxLength(450);b.Property(x=>x.RequestHash).HasColumnType("binary(32)");b.Property(x=>x.PassHash).HasColumnType("binary(32)");b.Property(x=>x.ProtectedPass).HasMaxLength(2048);b.Property(x=>x.Reference).HasMaxLength(40);b.Property(x=>x.Time).HasMaxLength(5);b.Property(x=>x.Purpose).HasMaxLength(4000);b.Property(x=>x.GuidanceMethod).HasMaxLength(200);b.Property(x=>x.BranchName).HasMaxLength(120);b.Property(x=>x.ServiceName).HasMaxLength(120);b.Property(x=>x.Address).HasMaxLength(1000);b.Property(x=>x.City).HasMaxLength(200);b.Property(x=>x.Status).HasMaxLength(30);b.Property(x=>x.JourneyState).HasMaxLength(30);b.Property(x=>x.CancellationReason).HasMaxLength(1000);b.Property(x=>x.VerifiedById).HasMaxLength(450);b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();b.Property(x=>x.Latitude).HasPrecision(10,7);b.Property(x=>x.Longitude).HasPrecision(10,7);
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.NoAction);b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.VerifiedById).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Branch>().WithMany().HasForeignKey(x=>new{x.BranchId,x.OrganizationId}).HasPrincipalKey(x=>new{x.Id,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<TicketService>().WithMany().HasForeignKey(x=>new{x.ServiceId,x.BranchId,x.OrganizationId}).HasPrincipalKey(x=>new{x.Id,x.BranchId,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.UserId,x.CommandId}).IsUnique();b.HasIndex(x=>x.Reference).IsUnique();b.HasIndex(x=>new{x.UserId,x.StartsAt,x.EndsAt});b.HasIndex(x=>new{x.BranchId,x.StartsAt,x.EndsAt});b.HasIndex(x=>new{x.OrganizationId,x.CreatedAt,x.Id});b.HasIndex(x=>new{x.Status,x.HoldExpiresAt});
    }
}
public sealed class BookingEventConfiguration:IEntityTypeConfiguration<BookingEvent>
{
    public void Configure(EntityTypeBuilder<BookingEvent> b)
    {b.ToTable("BookingEvents");b.HasKey(x=>x.Id);b.Property(x=>x.ActorId).HasMaxLength(450);b.Property(x=>x.ActorRole).HasMaxLength(30);b.Property(x=>x.Event).HasMaxLength(60);b.Property(x=>x.From).HasMaxLength(30);b.Property(x=>x.To).HasMaxLength(30);b.Property(x=>x.Reason).HasMaxLength(1000);b.HasOne<Booking>().WithMany().HasForeignKey(x=>x.BookingId).OnDelete(DeleteBehavior.NoAction);b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.ActorId).OnDelete(DeleteBehavior.NoAction);b.HasIndex(x=>new{x.BookingId,x.At,x.Id});}
}
public sealed class BookingProposalConfiguration:IEntityTypeConfiguration<BookingProposal>
{
    public void Configure(EntityTypeBuilder<BookingProposal> b)
    {b.ToTable("BookingProposals");b.HasKey(x=>x.BookingId);b.Property(x=>x.Time).HasMaxLength(5);b.Property(x=>x.Reason).HasMaxLength(1000);b.HasOne<Booking>().WithOne(x=>x.Proposal).HasForeignKey<BookingProposal>(x=>x.BookingId).OnDelete(DeleteBehavior.NoAction);b.HasOne<Branch>().WithMany().HasForeignKey(x=>new{x.BranchId,x.OrganizationId}).HasPrincipalKey(x=>new{x.Id,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);b.HasOne<TicketService>().WithMany().HasForeignKey(x=>new{x.ServiceId,x.BranchId,x.OrganizationId}).HasPrincipalKey(x=>new{x.Id,x.BranchId,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);}
}
