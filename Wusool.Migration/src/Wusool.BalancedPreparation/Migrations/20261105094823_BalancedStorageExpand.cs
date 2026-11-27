using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.BalancedPreparation.Migrations
{
    /// <inheritdoc />
    public partial class BalancedStorageExpand : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PreparationMigrationGuards.Expansion);
            migrationBuilder.AddColumn<bool>(
                name: "CareerPresent",
                table: "UserProfiles",
                type: "bit",
                nullable: false,
                defaultValue: false)
                .Annotation("Relational:DefaultConstraintName", "DF_UserProfiles_CareerPresent");

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EducationLevel",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmploymentStatus",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Gpa",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GraduationYear",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LinkedinUrl",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Major",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PortfolioUrl",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProfessionalSummary",
                table: "UserProfiles",
                type: "nvarchar(4000)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Skills",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "University",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "YearsExperience",
                table: "UserProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PersonalNotifications",
                columns: table => new
                {
                    SourceKind = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: false),
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    ResourceType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ResourceReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    BookingReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonalNotifications", x => new { x.SourceKind, x.Id })
                        .Annotation("SqlServer:Clustered", true);
                    table.CheckConstraint("CK_PersonalNotifications_Final_1", "([SourceKind]='user' AND [ResourceType] IS NULL AND [ResourceReference] IS NULL AND [UpdatedAt] IS NULL) OR ([SourceKind]='admin' AND [BookingReference] IS NULL AND [UpdatedAt] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_PersonalNotifications_User",
                        column: x => x.RecipientUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SavedItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Kind = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CatalogServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TicketServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LegacyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LegacyVersion = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, computedColumnSql: "COALESCE([OrganizationId],[CatalogServiceId],[TicketServiceId],[BranchId])", stored: true),
                    MigratedFromLegacy = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedItems", x => x.Id)
                        .Annotation("SqlServer:Clustered", true);
                    table.CheckConstraint("CK_SavedItems_Final_1", "([Kind]='organization' AND [OrganizationId] IS NOT NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NULL AND [BranchId] IS NULL) OR ([Kind]='catalog-service' AND [OrganizationId] IS NULL AND [CatalogServiceId] IS NOT NULL AND [TicketServiceId] IS NULL AND [BranchId] IS NULL) OR ([Kind]='service' AND [OrganizationId] IS NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NOT NULL AND [BranchId] IS NULL) OR ([Kind]='branch' AND [OrganizationId] IS NULL AND [CatalogServiceId] IS NULL AND [TicketServiceId] IS NULL AND [BranchId] IS NOT NULL)");
                    table.CheckConstraint("CK_SavedItems_Final_2", "([MigratedFromLegacy]=0 AND [LegacyId] IS NULL AND [LegacyVersion] IS NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL) OR ([MigratedFromLegacy]=1 AND [Kind]='branch' AND [LegacyId] IS NULL AND [LegacyVersion] IS NULL AND [CreatedAt] IS NULL AND [UpdatedAt] IS NULL) OR ([MigratedFromLegacy]=1 AND [Kind]<>'branch' AND [LegacyId] IS NOT NULL AND [LegacyVersion] IS NOT NULL AND [CreatedAt] IS NOT NULL AND [UpdatedAt] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_SavedItems_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SavedItems_CatalogServiceId",
                        column: x => x.CatalogServiceId,
                        principalTable: "CatalogServices",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SavedItems_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SavedItems_TicketServiceId",
                        column: x => x.TicketServiceId,
                        principalTable: "TicketServices",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SavedItems_User",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserProfiles_CareerPresence",
                table: "UserProfiles",
                sql: "[CareerPresent]=1 OR ([City] IS NULL AND [EducationLevel] IS NULL AND [University] IS NULL AND [Major] IS NULL AND [GraduationYear] IS NULL AND [Gpa] IS NULL AND [EmploymentStatus] IS NULL AND [YearsExperience] IS NULL AND [Skills] IS NULL AND [LinkedinUrl] IS NULL AND [PortfolioUrl] IS NULL AND [ProfessionalSummary] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_PersonalNotifications_Recipient_Source_Created_Id",
                table: "PersonalNotifications",
                columns: new[] { "RecipientUserId", "SourceKind", "CreatedAt", "Id" })
                .Annotation("SqlServer:Clustered", false);

            migrationBuilder.CreateIndex(
                name: "IX_SavedItems_BranchId",
                table: "SavedItems",
                column: "BranchId",
                filter: "[BranchId] IS NOT NULL")
                .Annotation("SqlServer:Clustered", false);

            migrationBuilder.CreateIndex(
                name: "IX_SavedItems_CatalogServiceId",
                table: "SavedItems",
                column: "CatalogServiceId",
                filter: "[CatalogServiceId] IS NOT NULL")
                .Annotation("SqlServer:Clustered", false);

            migrationBuilder.CreateIndex(
                name: "IX_SavedItems_OrganizationId",
                table: "SavedItems",
                column: "OrganizationId",
                filter: "[OrganizationId] IS NOT NULL")
                .Annotation("SqlServer:Clustered", false);

            migrationBuilder.CreateIndex(
                name: "IX_SavedItems_TicketServiceId",
                table: "SavedItems",
                column: "TicketServiceId",
                filter: "[TicketServiceId] IS NOT NULL")
                .Annotation("SqlServer:Clustered", false);

            migrationBuilder.CreateIndex(
                name: "UX_SavedItems_Kind_Legacy",
                table: "SavedItems",
                columns: new[] { "Kind", "LegacyId" },
                unique: true,
                filter: "[LegacyId] IS NOT NULL")
                .Annotation("SqlServer:Clustered", false);

            migrationBuilder.CreateIndex(
                name: "UX_SavedItems_User_Kind_Target",
                table: "SavedItems",
                columns: new[] { "UserId", "Kind", "TargetId" },
                unique: true)
                .Annotation("SqlServer:Clustered", false);
            migrationBuilder.Sql("IF (SELECT COUNT(*) FROM sys.tables)<>153 THROW 51000,N'Unexpected staged table count; stop',1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
            => throw new NotSupportedException("No automatic destructive rollback. Follow the separately approved recovery plan.");
    }
}
