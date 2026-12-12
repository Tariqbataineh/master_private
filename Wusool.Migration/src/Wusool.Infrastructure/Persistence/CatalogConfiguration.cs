using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;

namespace Wusool.Infrastructure.Persistence;

public sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> b)
    {
        b.ToTable("Organizations"); b.HasKey(x=>x.Id);
        b.Property(x=>x.CreatedByUserId).HasMaxLength(450);b.Property(x=>x.CreationHash).HasColumnType("binary(32)");
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.CreatedByUserId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.CreatedByUserId,x.CreationKey}).IsUnique().HasFilter("[CreatedByUserId] IS NOT NULL AND [CreationKey] IS NOT NULL");
        b.Property(x=>x.Name).HasMaxLength(500); b.Property(x=>x.Type).HasMaxLength(200);
        b.Property(x=>x.PublicDescription).HasMaxLength(10000); b.Property(x=>x.City).HasMaxLength(500);
        b.Property(x=>x.Address).HasMaxLength(2000); b.Property(x=>x.ContactPhone).HasMaxLength(100);
        b.Property(x=>x.ContactEmail).HasMaxLength(254);b.Property(x=>x.Website).HasMaxLength(2048);b.Property(x=>x.Notes).HasMaxLength(10000);
        b.Property(x=>x.Governorate).HasMaxLength(500);b.Property(x=>x.GooglePlaceId).HasMaxLength(500);
        b.Property(x=>x.Latitude).HasPrecision(10,7);b.Property(x=>x.Longitude).HasPrecision(10,7);
        b.Property(x=>x.RepresentativeUserId).HasMaxLength(450);
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.RepresentativeUserId).OnDelete(DeleteBehavior.NoAction);
        b.Property(x=>x.Status).HasMaxLength(50); b.Property(x=>x.ApprovalStatus).HasMaxLength(50);
        b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasIndex(x=>new{x.Status,x.ApprovalStatus,x.IsDeleted});
    }
}
public sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> b)
    {
        b.ToTable("Branches",t=>{t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_Branches_Latitude","[Latitude] IS NULL OR ([Latitude] >= -90 AND [Latitude] <= 90)");
            t.HasCheckConstraint("CK_Branches_Longitude","[Longitude] IS NULL OR ([Longitude] >= -180 AND [Longitude] <= 180)");
        }); b.HasKey(x=>x.Id); b.HasAlternateKey(x=>new{x.Id,x.OrganizationId});
        b.Property(x=>x.CreatedByUserId).HasMaxLength(450);b.Property(x=>x.CreationHash).HasColumnType("binary(32)");
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.CreatedByUserId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.CreatedByUserId,x.CreationKey}).IsUnique().HasFilter("[CreatedByUserId] IS NOT NULL AND [CreationKey] IS NOT NULL");
        b.Property(x=>x.Name).HasMaxLength(500); b.Property(x=>x.City).HasMaxLength(500);
        b.Property(x=>x.Address).HasMaxLength(2000); b.Property(x=>x.Status).HasMaxLength(50);
        b.Property(x=>x.Code).HasMaxLength(100);b.Property(x=>x.Type).HasMaxLength(200);b.Property(x=>x.District).HasMaxLength(500);
        b.Property(x=>x.Governorate).HasMaxLength(500);b.Property(x=>x.GooglePlaceId).HasMaxLength(500);
        b.Property(x=>x.Phone).HasMaxLength(100);b.Property(x=>x.Email).HasMaxLength(254);b.Property(x=>x.Description).HasMaxLength(10000);
        b.HasMany(x=>x.DeclaredServices).WithOne().HasForeignKey(x=>x.BranchId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<OperatingSchedule>().WithMany().HasForeignKey(x=>new{x.OperatingScheduleId,x.Id}).HasPrincipalKey(x=>new{x.Id,x.BranchId}).OnDelete(DeleteBehavior.NoAction);
        b.Property(x=>x.Latitude).HasPrecision(10,7); b.Property(x=>x.Longitude).HasPrecision(10,7);
        b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasOne(x=>x.Organization).WithMany(x=>x.Branches).HasForeignKey(x=>x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.OrganizationId,x.Status,x.IsPublished,x.Active,x.IsDeleted});
    }
}
public sealed class CatalogServiceConfiguration : IEntityTypeConfiguration<CatalogService>
{
    public void Configure(EntityTypeBuilder<CatalogService> b)
    {
        b.ToTable("CatalogServices"); b.HasKey(x=>x.Id); b.HasAlternateKey(x=>new{x.Id,x.OrganizationId});
        b.Property(x=>x.Name).HasMaxLength(500); b.Property(x=>x.Description).HasMaxLength(10000);
        b.Property(x=>x.Category).HasMaxLength(200); b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasOne(x=>x.Organization).WithMany().HasForeignKey(x=>x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
    }
}
public sealed class BranchServiceConfiguration : IEntityTypeConfiguration<BranchService>
{
    public void Configure(EntityTypeBuilder<BranchService> b)
    {
        b.ToTable("BranchServices"); b.HasKey(x=>new{x.BranchId,x.ServiceId});
        // Composite keys prevent cross-organization service assignments at SQL level.
        b.HasOne(x=>x.Branch).WithMany(x=>x.Services).HasForeignKey(x=>new{x.BranchId,x.OrganizationId}).HasPrincipalKey(x=>new{x.Id,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);
        b.HasOne(x=>x.Service).WithMany().HasForeignKey(x=>new{x.ServiceId,x.OrganizationId}).HasPrincipalKey(x=>new{x.Id,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);
    }
}
public sealed class OrganizationMembershipConfiguration : IEntityTypeConfiguration<OrganizationMembership>
{
    public void Configure(EntityTypeBuilder<OrganizationMembership> b)
    {
        b.ToTable("OrganizationMemberships"); b.HasKey(x=>x.Id); b.HasAlternateKey(x=>new{x.Id,x.OrganizationId});
        b.Property(x=>x.UserId).HasMaxLength(450); b.Property(x=>x.MembershipRole).HasMaxLength(50);
        b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne(x=>x.Organization).WithMany().HasForeignKey(x=>x.OrganizationId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.UserId,x.OrganizationId}).IsUnique(); b.HasIndex(x=>new{x.UserId,x.Active});
        b.HasIndex(x=>x.UserId).IsUnique().HasFilter("[Active] = 1");
    }
}
public sealed class MembershipBranchConfiguration : IEntityTypeConfiguration<MembershipBranch>
{
    public void Configure(EntityTypeBuilder<MembershipBranch> b)
    {
        b.ToTable("MembershipBranches"); b.HasKey(x=>new{x.MembershipId,x.BranchId});
        b.HasOne(x=>x.Membership).WithMany(x=>x.Branches).HasForeignKey(x=>new{x.MembershipId,x.OrganizationId}).HasPrincipalKey(x=>new{x.Id,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);
        b.HasOne(x=>x.Branch).WithMany().HasForeignKey(x=>new{x.BranchId,x.OrganizationId}).HasPrincipalKey(x=>new{x.Id,x.OrganizationId}).OnDelete(DeleteBehavior.NoAction);
    }
}
public sealed class UserSavedPlaceConfiguration : IEntityTypeConfiguration<UserSavedPlace>
{
    public void Configure(EntityTypeBuilder<UserSavedPlace> b)
    {
        // Legacy/expanded models keep the original composite-key table; the compat runtime model re-parents this
        // entity under SavedItemRecord (TPH over SavedItems), see Consolidation136Compatibility.
        b.HasBaseType((Type?)null); b.Ignore(x=>x.Id); b.Ignore(x=>x.Version); b.Ignore(x=>x.CreatedAt); b.Ignore(x=>x.UpdatedAt);
        b.ToTable("UserSavedPlaces"); b.HasKey(x=>new{x.UserId,x.BranchId}).IsClustered(false); b.Property(x=>x.UserId).HasMaxLength(450);
        // 450 Unicode characters plus a GUID exceeds SQL Server's 900-byte clustered-key limit.
        // Keep the logical owner key intact as a nonclustered key (916 < 1700 bytes).
        b.HasIndex(x=>x.BranchId).IsClustered();
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne(x=>x.Branch).WithMany().HasForeignKey(x=>x.BranchId).OnDelete(DeleteBehavior.NoAction);
    }
}
public sealed class UserNotificationConfiguration : IEntityTypeConfiguration<UserNotification>
{
    public void Configure(EntityTypeBuilder<UserNotification> b)
    {
        b.ToTable("UserNotifications"); b.Property(x=>x.OwnerId).HasMaxLength(450);
        b.Property(x=>x.Message).HasMaxLength(10000); b.Property(x=>x.BookingReference).HasMaxLength(200);
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.OwnerId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x=>new{x.OwnerId,x.CreatedAt,x.Id});
    }
}
public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> b)
    {
        b.ToTable("AuditEvents"); b.HasKey(x=>x.Id); b.Property(x=>x.ActorId).HasMaxLength(450);
        b.Property(x=>x.Action).HasMaxLength(100); b.Property(x=>x.ResourceType).HasMaxLength(100); b.Property(x=>x.ResourceId).HasMaxLength(450);
        b.Property(x=>x.Reason).HasMaxLength(4000);
        b.HasIndex(x=>new{x.ResourceType,x.ResourceId,x.OccurredAt}); b.HasIndex(x=>new{x.ActorId,x.OccurredAt});
    }
}
