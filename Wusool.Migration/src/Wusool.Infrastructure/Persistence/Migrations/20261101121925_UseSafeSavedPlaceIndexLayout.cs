using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UseSafeSavedPlaceIndexLayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_UserSavedPlaces",
                table: "UserSavedPlaces");

            migrationBuilder.DropIndex(
                name: "IX_UserSavedPlaces_BranchId",
                table: "UserSavedPlaces");

            migrationBuilder.AddPrimaryKey(
                name: "PK_UserSavedPlaces",
                table: "UserSavedPlaces",
                columns: new[] { "UserId", "BranchId" })
                .Annotation("SqlServer:Clustered", false);

            migrationBuilder.CreateIndex(
                name: "IX_UserSavedPlaces_BranchId",
                table: "UserSavedPlaces",
                column: "BranchId")
                .Annotation("SqlServer:Clustered", true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Rollback requires an explicitly reviewed restoration plan; no automatic narrowing or data deletion.");
        }
    }
}
