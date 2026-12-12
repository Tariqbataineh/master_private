using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScheduledReportRecipient : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RecipientEmail",
                table: "ScheduledReports",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RecipientEmail",
                table: "ScheduledReports");
        }
    }
}
