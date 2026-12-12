using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Profiles;
using Wusool.Domain.Catalog;
namespace Wusool.Infrastructure.Persistence;
public sealed class OrganizationRegistrationConfiguration:IEntityTypeConfiguration<OrganizationRegistrationRequest>
{
 public void Configure(EntityTypeBuilder<OrganizationRegistrationRequest> b){
  b.ToTable("OrganizationRegistrationRequests",t=>{t.HasCheckConstraint("CK_OrgRegistration_State","[State] IN ('pending','approved','rejected')");t.HasCheckConstraint("CK_OrgRegistration_Document","DATALENGTH([DocumentContent]) BETWEEN 1 AND 5242880");});
  b.HasKey(x=>x.Id);b.Property(x=>x.UserId).HasMaxLength(450);b.HasIndex(x=>x.UserId).IsUnique();
  b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.Restrict);
  b.HasOne<Organization>().WithMany().HasForeignKey(x=>x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
  b.Property(x=>x.OrganizationType).HasMaxLength(200);b.Property(x=>x.Category).HasMaxLength(200);b.Property(x=>x.Name).HasMaxLength(500);
  b.Property(x=>x.RegistrationNumber).HasMaxLength(200);b.Property(x=>x.RepresentativeName).HasMaxLength(80);b.Property(x=>x.JobTitle).HasMaxLength(200);
  b.Property(x=>x.Phone).HasMaxLength(30);b.Property(x=>x.Address).HasMaxLength(2000);b.Property(x=>x.DocumentName).HasMaxLength(180);b.Property(x=>x.DocumentMime).HasMaxLength(100);
  b.Property(x=>x.DocumentContent).HasMaxLength(5242880);b.Property(x=>x.State).HasMaxLength(30);b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
  b.HasIndex(x=>new{x.State,x.RequestedAt});
 }
}
