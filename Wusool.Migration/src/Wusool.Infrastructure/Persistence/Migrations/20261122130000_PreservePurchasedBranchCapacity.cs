using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Wusool.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WusoolDbContext))]
[Migration("20261122130000_PreservePurchasedBranchCapacity")]
public sealed class PreservePurchasedBranchCapacity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql(CatalogCapacitySql.EffectiveBranchTrigger);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql(CatalogCapacitySql.BranchTrigger);
}
