using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrganizationFloorDeclarationsAndMediaAuthoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AuthoringMetadataJson",
                table: "BranchMedia",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeclaredAccessibilityJson",
                table: "BranchFloors",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AuthoringMetadataJson",
                table: "BranchMedia");

            migrationBuilder.DropColumn(
                name: "DeclaredAccessibilityJson",
                table: "BranchFloors");
        }
    }
}
