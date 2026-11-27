using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Profiles;

namespace Wusool.Infrastructure.Persistence;

public sealed class ProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> b)
    {
        b.ToTable("UserProfiles", t => {
            t.HasCheckConstraint("CK_UserProfiles_Name", "LEN(LTRIM(RTRIM([Name]))) BETWEEN 1 AND 80");
            t.HasCheckConstraint("CK_UserProfiles_Phone", "LEN([ContactPhone]) BETWEEN 8 AND 25");
        });
        b.HasKey(x=>x.UserId); b.Property(x=>x.UserId).HasMaxLength(450);
        b.Property(x=>x.Name).HasMaxLength(80).IsRequired();
        b.Property(x=>x.ContactPhone).HasMaxLength(25).IsRequired();
        b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasOne<IdentityUser>().WithOne().HasForeignKey<UserProfile>(x=>x.UserId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne(x=>x.Career).WithOne().HasForeignKey<UserCareerProfile>(x=>x.UserId).OnDelete(DeleteBehavior.NoAction);
    }
}
public sealed class CareerConfiguration : IEntityTypeConfiguration<UserCareerProfile>
{
    public void Configure(EntityTypeBuilder<UserCareerProfile> b)
    {
        b.ToTable("UserCareerProfiles");b.HasKey(x=>x.UserId);b.Property(x=>x.UserId).HasMaxLength(450);
        // Active career controls are optional free text, not invented numbers/enumerations.
        // SQL nvarchar(max) preserves source fields without a previously nonexistent per-field cap.
        foreach(var p in typeof(UserCareerProfile).GetProperties().Where(p=>p.Name!="UserId"))
            b.Property(p.Name).HasColumnType("nvarchar(max)");
        b.Property(x=>x.ProfessionalSummary).HasMaxLength(4000).HasColumnType("nvarchar(4000)");
    }
}
public sealed class CvConfiguration : IEntityTypeConfiguration<UserCvDocument>
{
    public void Configure(EntityTypeBuilder<UserCvDocument> b)
    {
        b.ToTable("UserCvDocuments",t=>{
            t.HasCheckConstraint("CK_UserCvDocuments_Size","[Size] > 0 AND [Size] <= 8388608");
            t.HasCheckConstraint("CK_UserCvDocuments_State","[IsCurrent] = 0 OR [DeletionPending] = 0");
        });
        b.HasKey(x=>x.Id);b.Property(x=>x.UserId).HasMaxLength(450);
        b.Property(x=>x.StorageKey).HasMaxLength(32).IsUnicode(false).IsRequired();
        b.Property(x=>x.OriginalName).HasMaxLength(255).IsRequired();
        b.Property(x=>x.MediaType).HasMaxLength(100).IsUnicode(false).IsRequired();
        b.Property(x=>x.Sha256).HasMaxLength(32).IsFixedLength().IsRequired();
        b.HasIndex(x=>x.StorageKey).IsUnique();
        b.HasIndex(x=>x.UserId).IsUnique().HasFilter("[IsCurrent] = 1");
        b.HasIndex(x=>new{x.UserId,x.DeletionPending});
        b.HasOne<UserProfile>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.NoAction);
    }
}
