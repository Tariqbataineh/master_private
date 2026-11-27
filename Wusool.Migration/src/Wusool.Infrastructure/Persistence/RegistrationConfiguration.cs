using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Profiles;

namespace Wusool.Infrastructure.Persistence;

public sealed class RegistrationConfiguration:IEntityTypeConfiguration<UserRegistration>
{
    public void Configure(EntityTypeBuilder<UserRegistration> b)
    {
        b.ToTable("UserRegistrations");b.HasKey(x=>x.UserId);b.Property(x=>x.UserId).HasMaxLength(450);
        b.Property(x=>x.ConsentDocumentHash).HasColumnType("binary(32)");b.Property(x=>x.Version).IsConcurrencyToken().ValueGeneratedNever();
        b.HasOne<IdentityUser>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.NoAction);
    }
}
