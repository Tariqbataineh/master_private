using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StripeSandboxCheckoutAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StripeCheckoutAttempts",
                columns: table => new
                {
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanPriceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodMonths = table.Column<int>(type: "int", nullable: false),
                    ReturnOrigin = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    SessionId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    PaymentIntentId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StripeCheckoutAttempts", x => x.PaymentId);
                    table.CheckConstraint("CK_StripeCheckout_Period", "[PeriodMonths] IN (1,12)");
                    table.ForeignKey(
                        name: "FK_StripeCheckoutAttempts_PaymentTransactions_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "PaymentTransactions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StripeCheckoutAttempts_PlanPrices_PlanPriceId",
                        column: x => x.PlanPriceId,
                        principalTable: "PlanPrices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_StripeCheckoutAttempts_PaymentIntentId",
                table: "StripeCheckoutAttempts",
                column: "PaymentIntentId",
                unique: true,
                filter: "[PaymentIntentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StripeCheckoutAttempts_PlanPriceId",
                table: "StripeCheckoutAttempts",
                column: "PlanPriceId");

            migrationBuilder.CreateIndex(
                name: "IX_StripeCheckoutAttempts_SessionId",
                table: "StripeCheckoutAttempts",
                column: "SessionId",
                unique: true,
                filter: "[SessionId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StripeCheckoutAttempts");
        }
    }
}
