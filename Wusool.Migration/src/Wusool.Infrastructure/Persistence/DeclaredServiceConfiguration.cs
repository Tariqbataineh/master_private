using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wusool.Domain.Catalog;

namespace Wusool.Infrastructure.Persistence;

public sealed class DeclaredServiceConfiguration:IEntityTypeConfiguration<BranchDeclaredService>
{
    public void Configure(EntityTypeBuilder<BranchDeclaredService> b)
    {b.ToTable("BranchDeclaredServices",t=>t.UseSqlOutputClause(false));b.HasKey(x=>new{x.BranchId,x.Position});b.Property(x=>x.Name).HasMaxLength(500);b.Property(x=>x.IsArchived).HasDefaultValue(false);b.HasQueryFilter(x=>!x.IsArchived);}
}
