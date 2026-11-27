using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <summary>Branch capacity follows the purchased subscription entitlement instead of a fixed two.</summary>
    [DbContext(typeof(WusoolDbContext))]
    [Migration("20261118090000_BranchCapacityFromSubscription")]
    public partial class BranchCapacityFromSubscription : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(CatalogCapacitySql.BranchTrigger);
        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(CatalogCapacitySql.BranchTriggerFixedTwo);
    }
}
