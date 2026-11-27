using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserAccessNeedsAndTypedPlaceSubmissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccessibilityNotes",
                table: "PlaceSubmissions",
                type: "nvarchar(max)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlaceType",
                table: "PlaceSubmissions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "UserAccessNeeds",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    GuidanceMethod = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserAccessNeeds", x => x.UserId);
                    table.CheckConstraint("CK_UserAccessNeeds_Guidance", "[GuidanceMethod] IN ('text','voice','both')");
                    table.ForeignKey(
                        name: "FK_UserAccessNeeds_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UserAccessNeedSelections",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserAccessNeedSelections", x => new { x.UserId, x.Kind, x.Code });
                    table.CheckConstraint("CK_UserAccessNeedSelections_Kind", "[Kind] IN ('need','route')");
                    table.ForeignKey(
                        name: "FK_UserAccessNeedSelections_UserAccessNeeds_UserId",
                        column: x => x.UserId,
                        principalTable: "UserAccessNeeds",
                        principalColumn: "UserId");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserAccessNeedSelections");

            migrationBuilder.DropTable(
                name: "UserAccessNeeds");

            migrationBuilder.DropColumn(
                name: "AccessibilityNotes",
                table: "PlaceSubmissions");

            migrationBuilder.DropColumn(
                name: "PlaceType",
                table: "PlaceSubmissions");
        }
    }
}
