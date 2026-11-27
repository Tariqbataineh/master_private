using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdminSupportDocumentsAndTypedForms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssignedToUserId",
                table: "SupportRequests",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                table: "SupportRequests",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExpiresOn",
                table: "OrganizationDocuments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReplacedByDocumentId",
                table: "OrganizationDocuments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DomainFormAnswers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefinitionVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Target = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ResourceId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    AnswersJson = table.Column<string>(type: "nvarchar(max)", maxLength: 60000, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DomainFormAnswers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DomainFormAnswers_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DomainFormAnswers_ConfigurationVersions_DefinitionVersionId",
                        column: x => x.DefinitionVersionId,
                        principalTable: "ConfigurationVersions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupportRequests_AssignedToUserId_Status_CreatedAt",
                table: "SupportRequests",
                columns: new[] { "AssignedToUserId", "Status", "CreatedAt" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_SupportRequests_Priority",
                table: "SupportRequests",
                sql: "[Priority] IS NULL OR [Priority] IN (N'Low',N'Medium',N'High',N'Urgent')");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDocuments_OrganizationId_State_ExpiresOn",
                table: "OrganizationDocuments",
                columns: new[] { "OrganizationId", "State", "ExpiresOn" });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDocuments_ReplacedByDocumentId",
                table: "OrganizationDocuments",
                column: "ReplacedByDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_DomainFormAnswers_DefinitionVersionId",
                table: "DomainFormAnswers",
                column: "DefinitionVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_DomainFormAnswers_OwnerId_Target_ResourceId_CreatedAt",
                table: "DomainFormAnswers",
                columns: new[] { "OwnerId", "Target", "ResourceId", "CreatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_OrganizationDocuments_OrganizationDocuments_ReplacedByDocumentId",
                table: "OrganizationDocuments",
                column: "ReplacedByDocumentId",
                principalTable: "OrganizationDocuments",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_SupportRequests_AspNetUsers_AssignedToUserId",
                table: "SupportRequests",
                column: "AssignedToUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrganizationDocuments_OrganizationDocuments_ReplacedByDocumentId",
                table: "OrganizationDocuments");

            migrationBuilder.DropForeignKey(
                name: "FK_SupportRequests_AspNetUsers_AssignedToUserId",
                table: "SupportRequests");

            migrationBuilder.DropTable(
                name: "DomainFormAnswers");

            migrationBuilder.DropIndex(
                name: "IX_SupportRequests_AssignedToUserId_Status_CreatedAt",
                table: "SupportRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SupportRequests_Priority",
                table: "SupportRequests");

            migrationBuilder.DropIndex(
                name: "IX_OrganizationDocuments_OrganizationId_State_ExpiresOn",
                table: "OrganizationDocuments");

            migrationBuilder.DropIndex(
                name: "IX_OrganizationDocuments_ReplacedByDocumentId",
                table: "OrganizationDocuments");

            migrationBuilder.DropColumn(
                name: "AssignedToUserId",
                table: "SupportRequests");

            migrationBuilder.DropColumn(
                name: "Priority",
                table: "SupportRequests");

            migrationBuilder.DropColumn(
                name: "ExpiresOn",
                table: "OrganizationDocuments");

            migrationBuilder.DropColumn(
                name: "ReplacedByDocumentId",
                table: "OrganizationDocuments");
        }
    }
}
