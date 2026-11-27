using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrganizationServiceImageScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CatalogServiceId",
                table: "MediaAssets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_CatalogServiceId_CatalogOrganizationId",
                table: "MediaAssets",
                columns: new[] { "CatalogServiceId", "CatalogOrganizationId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_MediaAssets_OrganizationServiceScope",
                table: "MediaAssets",
                sql: "[CatalogServiceId] IS NULL OR ([CatalogOrganizationId] IS NOT NULL AND [CatalogBranchId] IS NULL AND [CatalogTicketServiceId] IS NULL AND [CatalogDeclaredPosition] IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_MediaAssets_CatalogServices_CatalogServiceId_CatalogOrganizationId",
                table: "MediaAssets",
                columns: new[] { "CatalogServiceId", "CatalogOrganizationId" },
                principalTable: "CatalogServices",
                principalColumns: new[] { "Id", "OrganizationId" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new InvalidOperationException("Catalog image associations must be retained; use a reviewed forward migration for recovery.");
        }
    }
}
