using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UseSafeAccessNeedSelectionKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_UserAccessNeedSelections",
                table: "UserAccessNeedSelections");

            migrationBuilder.AddPrimaryKey(
                name: "PK_UserAccessNeedSelections",
                table: "UserAccessNeedSelections",
                columns: new[] { "UserId", "Kind", "Code" })
                .Annotation("SqlServer:Clustered", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_UserAccessNeedSelections",
                table: "UserAccessNeedSelections");

            migrationBuilder.AddPrimaryKey(
                name: "PK_UserAccessNeedSelections",
                table: "UserAccessNeedSelections",
                columns: new[] { "UserId", "Kind", "Code" });
        }
    }
}
