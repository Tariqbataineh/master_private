using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Catalog;

namespace Wusool.Infrastructure.Persistence;

public sealed class OperatingScheduleConfiguration:IEntityTypeConfiguration<OperatingSchedule>
{
    public void Configure(EntityTypeBuilder<OperatingSchedule> b)
    {
        b.ToTable("OperatingSchedules");b.HasKey(x=>x.Id);b.HasAlternateKey(x=>new{x.Id,x.BranchId});
        b.Property(x=>x.CreatedById).HasMaxLength(450);b.Property(x=>x.ContentHash).HasColumnType("binary(32)");
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.CreatedById).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Branch>().WithMany().HasForeignKey(x=>x.BranchId).OnDelete(DeleteBehavior.NoAction);
        b.HasMany(x=>x.Week).WithOne().HasForeignKey(x=>x.ScheduleId).OnDelete(DeleteBehavior.NoAction);
        b.HasMany(x=>x.SpecialDays).WithOne().HasForeignKey(x=>x.ScheduleId).OnDelete(DeleteBehavior.NoAction);
        b.HasMany(x=>x.Closures).WithOne().HasForeignKey(x=>x.ScheduleId).OnDelete(DeleteBehavior.NoAction);
    }
}
public sealed class WeeklyHoursConfiguration:IEntityTypeConfiguration<WeeklyHours>
{
    public void Configure(EntityTypeBuilder<WeeklyHours> b)
    {b.ToTable("WeeklyHours",t=>t.HasCheckConstraint("CK_WeeklyHours_Day","[Day] BETWEEN 0 AND 6"));b.HasKey(x=>new{x.ScheduleId,x.Day});b.HasMany(x=>x.Periods).WithOne().HasForeignKey(x=>new{x.ScheduleId,x.Day}).OnDelete(DeleteBehavior.NoAction);}
}
public sealed class OperatingPeriodConfiguration:IEntityTypeConfiguration<OperatingPeriod>
{
    public void Configure(EntityTypeBuilder<OperatingPeriod> b)
    {b.ToTable("OperatingPeriods",t=>t.HasCheckConstraint("CK_OperatingPeriods_Time","[OpenMinute] >= 0 AND [CloseMinute] <= 1439 AND [CloseMinute] > [OpenMinute]"));b.HasKey(x=>new{x.ScheduleId,x.Day,x.Position});}
}
public sealed class SpecialHoursConfiguration:IEntityTypeConfiguration<SpecialHours>
{
    public void Configure(EntityTypeBuilder<SpecialHours> b)
    {b.ToTable("SpecialHours");b.HasKey(x=>x.Id);b.Property(x=>x.Note).HasMaxLength(300);b.HasIndex(x=>new{x.ScheduleId,x.Date}).IsUnique();b.HasMany(x=>x.Periods).WithOne().HasForeignKey(x=>x.SpecialHoursId).OnDelete(DeleteBehavior.NoAction);}
}
public sealed class SpecialOperatingPeriodConfiguration:IEntityTypeConfiguration<SpecialOperatingPeriod>
{
    public void Configure(EntityTypeBuilder<SpecialOperatingPeriod> b)
    {b.ToTable("SpecialOperatingPeriods",t=>t.HasCheckConstraint("CK_SpecialOperatingPeriods_Time","[OpenMinute] >= 0 AND [CloseMinute] <= 1439 AND [CloseMinute] > [OpenMinute]"));b.HasKey(x=>new{x.SpecialHoursId,x.Position});}
}
public sealed class ClosedDateConfiguration:IEntityTypeConfiguration<ClosedDate>
{public void Configure(EntityTypeBuilder<ClosedDate> b){b.ToTable("ClosedDates");b.HasKey(x=>new{x.ScheduleId,x.Date});}}
public sealed class HoursChangeRequestConfiguration:IEntityTypeConfiguration<HoursChangeRequest>
{
    public void Configure(EntityTypeBuilder<HoursChangeRequest> b)
    {
        b.ToTable("HoursChangeRequests");b.HasKey(x=>x.Id);b.Property(x=>x.Status).HasMaxLength(30);b.Property(x=>x.Reason).HasMaxLength(500);b.Property(x=>x.ReviewReason).HasMaxLength(500);
        b.Property(x=>x.RequestedById).HasMaxLength(450);b.Property(x=>x.ReviewedById).HasMaxLength(450);b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasOne<Branch>().WithMany().HasForeignKey(x=>x.BranchId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<OperatingSchedule>().WithMany().HasForeignKey(x=>new{x.ProposedScheduleId,x.BranchId}).HasPrincipalKey(x=>new{x.Id,x.BranchId}).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<OperatingSchedule>().WithMany().HasForeignKey(x=>new{x.BeforeScheduleId,x.BranchId}).HasPrincipalKey(x=>new{x.Id,x.BranchId}).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.RequestedById).OnDelete(DeleteBehavior.NoAction);b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.ReviewedById).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>x.BranchId).IsUnique().HasFilter("[Status] = 'pending'");
    }
}
