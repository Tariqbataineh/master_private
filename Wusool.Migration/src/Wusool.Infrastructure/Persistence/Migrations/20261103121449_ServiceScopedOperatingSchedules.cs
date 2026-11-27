using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ServiceScopedOperatingSchedules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OperatingScheduleId",
                table: "TicketServices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketServices_OperatingScheduleId_BranchId",
                table: "TicketServices",
                columns: new[] { "OperatingScheduleId", "BranchId" });

            migrationBuilder.AddForeignKey(
                name: "FK_TicketServices_OperatingSchedules_OperatingScheduleId_BranchId",
                table: "TicketServices",
                columns: new[] { "OperatingScheduleId", "BranchId" },
                principalTable: "OperatingSchedules",
                principalColumns: new[] { "Id", "BranchId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TicketServices_OperatingSchedules_OperatingScheduleId_BranchId",
                table: "TicketServices");

            migrationBuilder.DropIndex(
                name: "IX_TicketServices_OperatingScheduleId_BranchId",
                table: "TicketServices");

            migrationBuilder.DropColumn(
                name: "OperatingScheduleId",
                table: "TicketServices");
        }
    }
}
