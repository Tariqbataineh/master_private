using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CatalogImagesAndCombinedCapacity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsRetired",
                table: "PrivateStoredFiles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "CatalogBranchId",
                table: "MediaAssets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CatalogDeclaredPosition",
                table: "MediaAssets",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CatalogOrganizationId",
                table: "MediaAssets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CatalogTicketServiceId",
                table: "MediaAssets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "BranchDeclaredServices",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_CatalogBranchId_CatalogDeclaredPosition",
                table: "MediaAssets",
                columns: new[] { "CatalogBranchId", "CatalogDeclaredPosition" });

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_CatalogBranchId_CatalogOrganizationId",
                table: "MediaAssets",
                columns: new[] { "CatalogBranchId", "CatalogOrganizationId" });

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_CatalogOrganizationId_CatalogBranchId_CatalogTicketServiceId",
                table: "MediaAssets",
                columns: new[] { "CatalogOrganizationId", "CatalogBranchId", "CatalogTicketServiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_CatalogTicketServiceId_CatalogBranchId",
                table: "MediaAssets",
                columns: new[] { "CatalogTicketServiceId", "CatalogBranchId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_MediaAssets_CatalogScope",
                table: "MediaAssets",
                sql: "([CatalogBranchId] IS NULL OR [CatalogOrganizationId] IS NOT NULL) AND ([CatalogTicketServiceId] IS NULL OR [CatalogBranchId] IS NOT NULL) AND ([CatalogDeclaredPosition] IS NULL OR ([CatalogBranchId] IS NOT NULL AND [CatalogTicketServiceId] IS NULL))");

            migrationBuilder.AddForeignKey(
                name: "FK_MediaAssets_BranchDeclaredServices_CatalogBranchId_CatalogDeclaredPosition",
                table: "MediaAssets",
                columns: new[] { "CatalogBranchId", "CatalogDeclaredPosition" },
                principalTable: "BranchDeclaredServices",
                principalColumns: new[] { "BranchId", "Position" });

            migrationBuilder.AddForeignKey(
                name: "FK_MediaAssets_Branches_CatalogBranchId_CatalogOrganizationId",
                table: "MediaAssets",
                columns: new[] { "CatalogBranchId", "CatalogOrganizationId" },
                principalTable: "Branches",
                principalColumns: new[] { "Id", "OrganizationId" });

            migrationBuilder.AddForeignKey(
                name: "FK_MediaAssets_Organizations_CatalogOrganizationId",
                table: "MediaAssets",
                column: "CatalogOrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_MediaAssets_TicketServices_CatalogTicketServiceId_CatalogBranchId",
                table: "MediaAssets",
                columns: new[] { "CatalogTicketServiceId", "CatalogBranchId" },
                principalTable: "TicketServices",
                principalColumns: new[] { "Id", "BranchId" });
            migrationBuilder.Sql(CatalogCapacitySql.KeyFunction);
            migrationBuilder.Sql(CatalogCapacitySql.Reconcile);
            migrationBuilder.Sql(CatalogCapacitySql.BranchTrigger);
            migrationBuilder.Sql(CatalogCapacitySql.ServiceTrigger("TicketServices","TR_TicketServices_CombinedCapacity"));
            migrationBuilder.Sql(CatalogCapacitySql.ServiceTrigger("BranchDeclaredServices","TR_DeclaredServices_CombinedCapacity"));
            foreach(var table in new[]{"Branches","TicketServices","BranchDeclaredServices","PrivateStoredFiles"})migrationBuilder.Sql(CatalogCapacitySql.RetentionTrigger(table));

        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new InvalidOperationException("Catalog history and private bytes must be retained. Recovery requires a verified backup and an explicit forward migration.");
        }
    }
}
