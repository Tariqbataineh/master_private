using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.BalancedPreparation.FinalMigrations
{
    /// <inheritdoc />
    public partial class BalancedStorageRetireEmptyLegacy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PreparationMigrationGuards.Retirement);
            migrationBuilder.DropTable(
                name: "AdminNotifications");

            migrationBuilder.DropTable(
                name: "OrganizationFavorites");

            migrationBuilder.DropTable(
                name: "ServiceFavorites");

            migrationBuilder.DropTable(
                name: "TicketServiceClosedDates");

            migrationBuilder.DropTable(
                name: "TicketServiceFavorites");

            migrationBuilder.DropTable(
                name: "TicketServiceSpecialHours");

            migrationBuilder.DropTable(
                name: "TicketServiceWeeklyHours");

            migrationBuilder.DropTable(
                name: "UserCareerProfiles");

            migrationBuilder.DropTable(
                name: "UserNotifications");

            migrationBuilder.DropTable(
                name: "UserSavedPlaces");
            migrationBuilder.Sql("IF (SELECT COUNT(*) FROM sys.tables)<>143 THROW 51000,N'Unexpected staged table count; stop',1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
            => throw new NotSupportedException("Retired source schema has no automatic data rollback. Separate recovery approval required.");
    }
}
