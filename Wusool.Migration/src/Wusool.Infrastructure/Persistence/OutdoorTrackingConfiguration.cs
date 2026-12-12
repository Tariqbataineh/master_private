using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Bookings;
using Wusool.Domain.Catalog;
namespace Wusool.Infrastructure.Persistence;
public sealed class OutdoorTrackingConfiguration:IEntityTypeConfiguration<OutdoorTrackingSession>
{
 public void Configure(EntityTypeBuilder<OutdoorTrackingSession> b){b.ToTable("OutdoorTrackingSessions",t=>{t.HasCheckConstraint("CK_OutdoorTracking_Position","([Latitude] IS NULL AND [Longitude] IS NULL) OR ([Latitude] BETWEEN -90 AND 90 AND [Longitude] BETWEEN -180 AND 180)");});b.HasKey(s=>s.Id);b.Property(s=>s.UserId).HasMaxLength(450);b.Property(s=>s.State).HasMaxLength(24);b.Property(s=>s.Latitude).HasPrecision(10,7);b.Property(s=>s.Longitude).HasPrecision(10,7);b.Property(s=>s.Version).IsConcurrencyToken().ValueGeneratedNever();b.HasIndex(s=>new{s.BookingId,s.State});b.HasIndex(s=>s.ExpiresAt);b.HasIndex(s=>new{s.BranchId,s.State});b.HasOne<Booking>().WithMany().HasForeignKey(s=>s.BookingId).OnDelete(DeleteBehavior.NoAction);b.HasOne<IdentityUser>().WithMany().HasForeignKey(s=>s.UserId).OnDelete(DeleteBehavior.NoAction);b.HasOne<Branch>().WithMany().HasForeignKey(s=>s.BranchId).OnDelete(DeleteBehavior.NoAction);}
}
