using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Profiles;

namespace Wusool.Infrastructure.Persistence;

public sealed class PrivateStoredFileConfiguration
    : IEntityTypeConfiguration<PrivateStoredFile>
{
    public void Configure(EntityTypeBuilder<PrivateStoredFile> builder)
    {
        builder.ToTable("PrivateStoredFiles");

        builder.HasKey(x => x.StorageKey);

        builder.Property(x => x.StorageKey)
            .HasMaxLength(32)
            .IsUnicode(false)
            .IsRequired();

        // Let each EF Core provider choose its native binary storage type.
        // SQL Server maps byte[] to varbinary(max); SQLite maps byte[] to BLOB.
        builder.Property(x => x.Content)
            .IsRequired();

        // Keep the SHA-256 payload constrained to 32 bytes in the model.
        // Provider-specific SQL column types are not forced onto SQLite.
        builder.Property(x => x.Sha256)
            .HasMaxLength(32)
            .IsFixedLength()
            .IsRequired();

        builder.Property(x => x.Size)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.IsConfirmed)
            .IsRequired();

        builder.Property(x => x.IsRetired).HasDefaultValue(false);
        builder.HasIndex(x => x.IsConfirmed);
    }
}
