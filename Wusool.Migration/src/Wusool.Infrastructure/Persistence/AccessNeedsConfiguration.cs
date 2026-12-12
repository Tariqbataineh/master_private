using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Schema.Profiles;
namespace Wusool.Infrastructure.Persistence;
/// <summary>Display, accessibility and access-needs preferences share one row per user (migration MergeUserPreferences).</summary>
public sealed class UserPreferencesConfiguration:IEntityTypeConfiguration<UserPreferences>
{
 public void Configure(EntityTypeBuilder<UserPreferences> b)
 {
  b.ToTable("UserPreferences",t=>
  {
   t.HasCheckConstraint("CK_UserPreferences_Display","[DisplayVersion] IS NOT NULL OR ([Language] IS NULL AND [Theme] IS NULL)");
   t.HasCheckConstraint("CK_UserPreferences_Size","([AccessibilityVersion] IS NULL AND [Size] IS NULL) OR ([AccessibilityVersion] IS NOT NULL AND [Size] IN ('normal','large','xlarge'))");
   t.HasCheckConstraint("CK_UserPreferences_Guidance","([NeedsVersion] IS NULL AND [GuidanceMethod] IS NULL) OR ([NeedsVersion] IS NOT NULL AND [GuidanceMethod] IN ('text','voice','both'))");
  });
  b.HasKey(x=>x.UserId);b.Property(x=>x.UserId).HasMaxLength(450);
  b.Property(x=>x.Language).HasMaxLength(100);b.Property(x=>x.Theme).HasMaxLength(100);
  b.Property(x=>x.Size).HasMaxLength(10);b.Property(x=>x.GuidanceMethod).HasMaxLength(10);
  b.Property(x=>x.DisplayVersion).IsConcurrencyToken().ValueGeneratedNever();
  b.Property(x=>x.AccessibilityVersion).IsConcurrencyToken().ValueGeneratedNever();
  b.Property(x=>x.NeedsVersion).IsConcurrencyToken().ValueGeneratedNever();
  b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.NoAction);
 }
}
public sealed class AccessNeedSelectionConfiguration:IEntityTypeConfiguration<UserAccessNeedSelection>
{
 public void Configure(EntityTypeBuilder<UserAccessNeedSelection> b){b.ToTable("UserAccessNeedSelections");b.HasKey(x=>new{x.UserId,x.Kind,x.Code}).IsClustered(false);b.Property(x=>x.UserId).HasMaxLength(450);b.Property(x=>x.Kind).HasMaxLength(10);b.Property(x=>x.Code).HasMaxLength(40);b.HasOne<UserPreferences>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.NoAction);b.ToTable(t=>t.HasCheckConstraint("CK_UserAccessNeedSelections_Kind","[Kind] IN ('need','route')"));}
}
