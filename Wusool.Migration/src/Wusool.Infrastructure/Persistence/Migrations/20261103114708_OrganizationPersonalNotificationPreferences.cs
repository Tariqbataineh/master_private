using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrganizationPersonalNotificationPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "NotifyBookings",
                table: "OrganizationMemberships",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NotifyBranchReviews",
                table: "OrganizationMemberships",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NotifyEmail",
                table: "OrganizationMemberships",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NotifyPayments",
                table: "OrganizationMemberships",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NotifyReports",
                table: "OrganizationMemberships",
                type: "bit",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NotifyBookings",
                table: "OrganizationMemberships");

            migrationBuilder.DropColumn(
                name: "NotifyBranchReviews",
                table: "OrganizationMemberships");

            migrationBuilder.DropColumn(
                name: "NotifyEmail",
                table: "OrganizationMemberships");

            migrationBuilder.DropColumn(
                name: "NotifyPayments",
                table: "OrganizationMemberships");

            migrationBuilder.DropColumn(
                name: "NotifyReports",
                table: "OrganizationMemberships");
        }
    }
}
