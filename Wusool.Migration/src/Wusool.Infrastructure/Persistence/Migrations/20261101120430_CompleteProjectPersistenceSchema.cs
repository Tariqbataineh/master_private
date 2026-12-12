using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompleteProjectPersistenceSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "TicketServices",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(120)",
                oldMaxLength: 120);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "TicketServices",
                type: "nvarchar(max)",
                maxLength: 10000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500);

            migrationBuilder.AlterColumn<string>(
                name: "ConfiguredById",
                table: "TicketServices",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldMaxLength: 450);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Bookings_Id_UserId_BranchId",
                table: "Bookings",
                columns: new[] { "Id", "UserId", "BranchId" });

            migrationBuilder.CreateTable(
                name: "AccessibilityFeatures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessibilityFeatures", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AccessibilityReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Subject = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IssueType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Severity = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ObservedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Latitude = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    ReviewedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessibilityReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccessibilityReports_AspNetUsers_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AccessibilityReports_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AccessibilityReports_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AccessibilityReports_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AccountSecurityStates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StatusReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DisabledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    InitialPasswordChangedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountSecurityStates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccountSecurityStates_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AccountSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    HandleHash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                    IssuedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DeviceLabel = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountSessions", x => x.Id);
                    table.CheckConstraint("CK_AccountSessions_Values", "[ExpiresAt] > [IssuedAt]");
                    table.ForeignKey(
                        name: "FK_AccountSessions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AdminNotifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResourceType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ResourceReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminNotifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdminNotifications_AspNetUsers_RecipientId",
                        column: x => x.RecipientId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AiProviderConfigurations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Endpoint = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    CredentialReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiProviderConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Announcements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Audience = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EndsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    CreatedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Announcements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Announcements_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AutomationDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Trigger = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomationDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BranchAccessibilityAssessments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Score = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProviderReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsDemo = table.Column<bool>(type: "bit", nullable: false),
                    VerifiedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchAccessibilityAssessments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BranchAccessibilityAssessments_AspNetUsers_VerifiedById",
                        column: x => x.VerifiedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BranchAccessibilityAssessments_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BranchFloors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchFloors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BranchFloors_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BranchReviewDecisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchReviewDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BranchReviewDecisions_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BranchReviewDecisions_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BranchTranslations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Language = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchTranslations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BranchTranslations_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BusinessRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Field = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Operator = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ComparisonValue = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ActionValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CatalogImportBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogImportBatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CatalogImportBatches_AspNetUsers_ApprovedById",
                        column: x => x.ApprovedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ConfigurationVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResourceType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ResourceKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    DefinitionJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AuthorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConfigurationVersions", x => x.Id);
                    table.CheckConstraint("CK_ConfigurationVersions_DefinitionJson", "ISJSON([DefinitionJson]) = 1");
                    table.ForeignKey(
                        name: "FK_ConfigurationVersions_AspNetUsers_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ContentEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Route = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Language = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DynamicFormDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Route = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PublishedVersion = table.Column<int>(type: "int", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DynamicFormDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FeatureFlags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    RolloutPercentage = table.Column<int>(type: "int", nullable: true),
                    Audience = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeatureFlags", x => x.Id);
                    table.CheckConstraint("CK_FeatureFlags_Values", "[RolloutPercentage] IS NULL OR [RolloutPercentage] BETWEEN 0 AND 100");
                });

            migrationBuilder.CreateTable(
                name: "Invoices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Number = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IssuedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DueAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoices", x => x.Id);
                    table.CheckConstraint("CK_Invoices_Values", "[Total] >= 0");
                    table.ForeignKey(
                        name: "FK_Invoices_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Invoices_Subscriptions_SubscriptionId",
                        column: x => x.SubscriptionId,
                        principalTable: "Subscriptions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "JobVacancies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Responsibilities = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Qualifications = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Skills = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EmploymentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    WorkArrangement = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Positions = table.Column<int>(type: "int", nullable: false),
                    ClosingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Accommodations = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ReviewReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReviewedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobVacancies", x => x.Id);
                    table.CheckConstraint("CK_JobVacancies_Values", "[Positions] BETWEEN 1 AND 10000");
                    table.ForeignKey(
                        name: "FK_JobVacancies_AspNetUsers_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_JobVacancies_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_JobVacancies_Branches_BranchId_OrganizationId",
                        columns: x => new { x.BranchId, x.OrganizationId },
                        principalTable: "Branches",
                        principalColumns: new[] { "Id", "OrganizationId" });
                    table.ForeignKey(
                        name: "FK_JobVacancies_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MaintenanceWindows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Message = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceWindows", x => x.Id);
                    table.CheckConstraint("CK_MaintenanceWindows_Values", "[EndsAt] IS NULL OR [EndsAt] > [StartsAt]");
                });

            migrationBuilder.CreateTable(
                name: "MediaAssets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    OriginalName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Length = table.Column<long>(type: "bigint", nullable: false),
                    ContentHash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                    UploadedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    SourceUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    ScanState = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaAssets", x => x.Id);
                    table.CheckConstraint("CK_MediaAssets_Values", "[Length] >= 0");
                    table.ForeignKey(
                        name: "FK_MediaAssets_AspNetUsers_UploadedById",
                        column: x => x.UploadedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MessageTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Language = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Body = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NavigationMenuItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Language = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    LocalRoute = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    RequiredPermission = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NavigationMenuItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NavigationMenuItems_NavigationMenuItems_ParentId",
                        column: x => x.ParentId,
                        principalTable: "NavigationMenuItems",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "NavigationVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    PublishedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NavigationVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NavigationVersions_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_NavigationVersions_AspNetUsers_PublishedById",
                        column: x => x.PublishedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_NavigationVersions_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OrganizationFavorites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationFavorites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationFavorites_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OrganizationFavorites_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OrganizationRegistrationDecisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationRegistrationDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationRegistrationDecisions_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OrganizationRegistrationDecisions_OrganizationRegistrationRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "OrganizationRegistrationRequests",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OrganizationTranslations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Language = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationTranslations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationTranslations_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PermissionDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PermissionDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlaceSubmissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    City = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlaceSubmissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlaceSubmissions_AspNetUsers_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlaceSubmissions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlaceSubmissions_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlatformSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ValueType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UpdatedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlatformSettings_AspNetUsers_UpdatedById",
                        column: x => x.UpdatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PrivilegedAccessRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TargetUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ReviewedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrivilegedAccessRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrivilegedAccessRequests_AspNetUsers_RequestedById",
                        column: x => x.RequestedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PrivilegedAccessRequests_AspNetUsers_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PrivilegedAccessRequests_AspNetUsers_TargetUserId",
                        column: x => x.TargetUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "QueueEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    JoinedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CalledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FinishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QueueEntries", x => x.Id);
                    table.CheckConstraint("CK_QueueEntries_Values", "[Number] > 0");
                    table.ForeignKey(
                        name: "FK_QueueEntries_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_QueueEntries_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_QueueEntries_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_QueueEntries_TicketServices_TicketServiceId",
                        column: x => x.TicketServiceId,
                        principalTable: "TicketServices",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_QueueEntries_TicketServices_TicketServiceId_BranchId",
                        columns: x => new { x.TicketServiceId, x.BranchId },
                        principalTable: "TicketServices",
                        principalColumns: new[] { "Id", "BranchId" });
                });

            migrationBuilder.CreateTable(
                name: "RequirementDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Required = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequirementDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RuntimeIncidents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Route = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SanitizedDetail = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RuntimeIncidents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScheduledReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ReportType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Schedule = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TimeZone = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    NextRunAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduledReports_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SecurityEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Event = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Detail = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecurityEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SecurityEvents_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SecurityEvents_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ServiceAvailability",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Capacity = table.Column<int>(type: "int", nullable: true),
                    Available = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceAvailability", x => x.Id);
                    table.CheckConstraint("CK_ServiceAvailability_Values", "[EndsAt] > [StartsAt] AND ([Capacity] IS NULL OR [Capacity] >= 0)");
                    table.ForeignKey(
                        name: "FK_ServiceAvailability_TicketServices_TicketServiceId",
                        column: x => x.TicketServiceId,
                        principalTable: "TicketServices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ServiceCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceCategories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ServiceCategories_ServiceCategories_ParentId",
                        column: x => x.ParentId,
                        principalTable: "ServiceCategories",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ServiceFavorites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceFavorites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ServiceFavorites_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ServiceFavorites_CatalogServices_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "CatalogServices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ServiceTranslations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Language = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Instructions = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceTranslations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ServiceTranslations_CatalogServices_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "CatalogServices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionUsage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Feature = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    Count = table.Column<long>(type: "bigint", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionUsage", x => x.Id);
                    table.CheckConstraint("CK_SubscriptionUsage_Values", "[Count] >= 0 AND [PeriodEnd] > [PeriodStart]");
                    table.ForeignKey(
                        name: "FK_SubscriptionUsage_Subscriptions_SubscriptionId",
                        column: x => x.SubscriptionId,
                        principalTable: "Subscriptions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SupportCaseEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    FromState = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ToState = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportCaseEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupportCaseEvents_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SupportCaseEvents_SupportRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "SupportRequests",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SupportMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsInternal = table.Column<bool>(type: "bit", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportMessages", x => x.Id);
                    table.UniqueConstraint("AK_SupportMessages_Id_RequestId", x => new { x.Id, x.RequestId });
                    table.ForeignKey(
                        name: "FK_SupportMessages_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SupportMessages_SupportRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "SupportRequests",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketServiceClosedDates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketServiceClosedDates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TicketServiceClosedDates_TicketServices_TicketServiceId",
                        column: x => x.TicketServiceId,
                        principalTable: "TicketServices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketServiceFavorites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TicketServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketServiceFavorites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TicketServiceFavorites_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TicketServiceFavorites_TicketServices_TicketServiceId",
                        column: x => x.TicketServiceId,
                        principalTable: "TicketServices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketServiceSpecialHours",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    IsClosed = table.Column<bool>(type: "bit", nullable: false),
                    OpenMinute = table.Column<int>(type: "int", nullable: true),
                    CloseMinute = table.Column<int>(type: "int", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketServiceSpecialHours", x => x.Id);
                    table.CheckConstraint("CK_TicketServiceSpecialHours_Values", "[IsClosed] = 1 OR ([OpenMinute] IS NOT NULL AND [CloseMinute] IS NOT NULL AND [OpenMinute] >= 0 AND [CloseMinute] <= 1440 AND [CloseMinute] > [OpenMinute])");
                    table.ForeignKey(
                        name: "FK_TicketServiceSpecialHours_TicketServices_TicketServiceId",
                        column: x => x.TicketServiceId,
                        principalTable: "TicketServices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketServiceTranslations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Language = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Instructions = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketServiceTranslations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TicketServiceTranslations_TicketServices_TicketServiceId",
                        column: x => x.TicketServiceId,
                        principalTable: "TicketServices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketServiceWeeklyHours",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Day = table.Column<int>(type: "int", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    IsOpen = table.Column<bool>(type: "bit", nullable: false),
                    OpenMinute = table.Column<int>(type: "int", nullable: true),
                    CloseMinute = table.Column<int>(type: "int", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketServiceWeeklyHours", x => x.Id);
                    table.CheckConstraint("CK_TicketServiceWeeklyHours_Values", "[Day] BETWEEN 0 AND 6 AND ([IsOpen] = 0 OR ([OpenMinute] IS NOT NULL AND [CloseMinute] IS NOT NULL AND [OpenMinute] >= 0 AND [CloseMinute] <= 1440 AND [CloseMinute] > [OpenMinute]))");
                    table.ForeignKey(
                        name: "FK_TicketServiceWeeklyHours_TicketServices_TicketServiceId",
                        column: x => x.TicketServiceId,
                        principalTable: "TicketServices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UserCareerSkills",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserCareerSkills", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserCareerSkills_UserProfiles_UserId",
                        column: x => x.UserId,
                        principalTable: "UserProfiles",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "UserDisplayPreferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Language = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Theme = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserDisplayPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserDisplayPreferences_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UserRecentPlaces",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ViewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRecentPlaces", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserRecentPlaces_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UserRecentPlaces_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WorkflowDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AccessibilityReportEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReportId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessibilityReportEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccessibilityReportEvents_AccessibilityReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "AccessibilityReports",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AccessibilityReportEvents_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AiAnalysisJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ProviderConfigurationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ProviderReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ErrorCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiAnalysisJobs", x => x.Id);
                    table.CheckConstraint("CK_AiAnalysisJobs_ResultJson", "[ResultJson] IS NULL OR ISJSON([ResultJson]) = 1");
                    table.ForeignKey(
                        name: "FK_AiAnalysisJobs_AiProviderConfigurations_ProviderConfigurationId",
                        column: x => x.ProviderConfigurationId,
                        principalTable: "AiProviderConfigurations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AiAnalysisJobs_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AiAnalysisJobs_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AiPromptTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Language = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Template = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ProviderConfigurationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiPromptTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiPromptTemplates_AiProviderConfigurations_ProviderConfigurationId",
                        column: x => x.ProviderConfigurationId,
                        principalTable: "AiProviderConfigurations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AnnouncementReads",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnnouncementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnnouncementReads", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnnouncementReads_Announcements_AnnouncementId",
                        column: x => x.AnnouncementId,
                        principalTable: "Announcements",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AnnouncementReads_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AutomationRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResourceType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ResourceReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ErrorCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FinishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomationRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AutomationRuns_AutomationDefinitions_DefinitionId",
                        column: x => x.DefinitionId,
                        principalTable: "AutomationDefinitions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CatalogSources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Browser = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Profile = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Origin = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SourceHash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogSources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CatalogSources_CatalogImportBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "CatalogImportBatches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "DynamicFormFields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FormId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Required = table.Column<bool>(type: "bit", nullable: false),
                    Placeholder = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ValidationPattern = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DynamicFormFields", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DynamicFormFields_DynamicFormDefinitions_FormId",
                        column: x => x.FormId,
                        principalTable: "DynamicFormDefinitions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "InvoiceLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: false),
                    UnitAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceLines", x => x.Id);
                    table.CheckConstraint("CK_InvoiceLines_Values", "[Quantity] > 0 AND [UnitAmount] >= 0 AND [Total] >= 0");
                    table.ForeignKey(
                        name: "FK_InvoiceLines_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "Invoices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PaymentTransactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ProviderReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ConfirmedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FailureCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentTransactions", x => x.Id);
                    table.CheckConstraint("CK_PaymentTransactions_Values", "[Amount] >= 0");
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "Invoices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "JobApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VacancyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Decision = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CandidateMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PrivateNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EmploymentStatus = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EmploymentStartAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    AcceptedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobApplications_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_JobApplications_JobVacancies_VacancyId",
                        column: x => x.VacancyId,
                        principalTable: "JobVacancies",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_JobApplications_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "VacancyQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VacancyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Required = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VacancyQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VacancyQuestions_JobVacancies_VacancyId",
                        column: x => x.VacancyId,
                        principalTable: "JobVacancies",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AccessibilityReportMedia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReportId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessibilityReportMedia", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccessibilityReportMedia_AccessibilityReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "AccessibilityReports",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AccessibilityReportMedia_MediaAssets_MediaAssetId",
                        column: x => x.MediaAssetId,
                        principalTable: "MediaAssets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BranchFacilities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeatureId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Available = table.Column<bool>(type: "bit", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EvidenceMediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VerifiedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchFacilities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BranchFacilities_AccessibilityFeatures_FeatureId",
                        column: x => x.FeatureId,
                        principalTable: "AccessibilityFeatures",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BranchFacilities_AspNetUsers_VerifiedById",
                        column: x => x.VerifiedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BranchFacilities_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BranchFacilities_MediaAssets_EvidenceMediaId",
                        column: x => x.EvidenceMediaId,
                        principalTable: "MediaAssets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BranchMedia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Caption = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Language = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchMedia", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BranchMedia_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BranchMedia_MediaAssets_MediaAssetId",
                        column: x => x.MediaAssetId,
                        principalTable: "MediaAssets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OrganizationDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ReviewedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationDocuments_AspNetUsers_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OrganizationDocuments_MediaAssets_MediaAssetId",
                        column: x => x.MediaAssetId,
                        principalTable: "MediaAssets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OrganizationDocuments_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "VisitReviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rating = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Comment = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    InformationAccuracy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Recommended = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PhotoMediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ModerationLocked = table.Column<bool>(type: "bit", nullable: false),
                    ReviewedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VisitReviews", x => x.Id);
                    table.CheckConstraint("CK_VisitReviews_Values", "[Rating] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_VisitReviews_AspNetUsers_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_VisitReviews_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_VisitReviews_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_VisitReviews_Bookings_BookingId_UserId_BranchId",
                        columns: x => new { x.BookingId, x.UserId, x.BranchId },
                        principalTable: "Bookings",
                        principalColumns: new[] { "Id", "UserId", "BranchId" });
                    table.ForeignKey(
                        name: "FK_VisitReviews_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_VisitReviews_MediaAssets_PhotoMediaId",
                        column: x => x.PhotoMediaId,
                        principalTable: "MediaAssets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "DeliveryOutbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Channel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Destination = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProtectedPayload = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ProviderReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastErrorCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryOutbox", x => x.Id);
                    table.CheckConstraint("CK_DeliveryOutbox_Values", "[Attempts] >= 0");
                    table.ForeignKey(
                        name: "FK_DeliveryOutbox_AspNetUsers_RecipientUserId",
                        column: x => x.RecipientUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DeliveryOutbox_MessageTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "MessageTemplates",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "NavigationJourneys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NavigationVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NavigationJourneys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NavigationJourneys_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_NavigationJourneys_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_NavigationJourneys_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_NavigationJourneys_NavigationVersions_NavigationVersionId",
                        column: x => x.NavigationVersionId,
                        principalTable: "NavigationVersions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "NavigationNodes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NavigationVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FloorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    X = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    Y = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NavigationNodes", x => x.Id);
                    table.UniqueConstraint("AK_NavigationNodes_Id_NavigationVersionId", x => new { x.Id, x.NavigationVersionId });
                    table.ForeignKey(
                        name: "FK_NavigationNodes_BranchFloors_FloorId",
                        column: x => x.FloorId,
                        principalTable: "BranchFloors",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_NavigationNodes_NavigationVersions_NavigationVersionId",
                        column: x => x.NavigationVersionId,
                        principalTable: "NavigationVersions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PermissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RolePermissions_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RolePermissions_PermissionDefinitions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "PermissionDefinitions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "QueueEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QueueEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QueueEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QueueEvents_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_QueueEvents_QueueEntries_QueueEntryId",
                        column: x => x.QueueEntryId,
                        principalTable: "QueueEntries",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ReportRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReportType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ErrorCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportRuns_AspNetUsers_RequestedById",
                        column: x => x.RequestedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ReportRuns_MediaAssets_MediaAssetId",
                        column: x => x.MediaAssetId,
                        principalTable: "MediaAssets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ReportRuns_ScheduledReports_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "ScheduledReports",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlanEntitlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Limit = table.Column<long>(type: "bigint", nullable: true),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanEntitlements", x => x.Id);
                    table.CheckConstraint("CK_PlanEntitlements_Values", "[Limit] IS NULL OR [Limit] >= 0");
                    table.ForeignKey(
                        name: "FK_PlanEntitlements_SubscriptionPlans_PlanId",
                        column: x => x.PlanId,
                        principalTable: "SubscriptionPlans",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PlanPrices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BillingCycle = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    ValidFrom = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ValidTo = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanPrices", x => x.Id);
                    table.CheckConstraint("CK_PlanPrices_Values", "[Amount] >= 0 AND ([ValidTo] IS NULL OR [ValidFrom] IS NULL OR [ValidTo] > [ValidFrom])");
                    table.ForeignKey(
                        name: "FK_PlanPrices_SubscriptionPlans_PlanId",
                        column: x => x.PlanId,
                        principalTable: "SubscriptionPlans",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SupportAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportAttachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupportAttachments_MediaAssets_MediaAssetId",
                        column: x => x.MediaAssetId,
                        principalTable: "MediaAssets",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SupportAttachments_SupportMessages_MessageId",
                        column: x => x.MessageId,
                        principalTable: "SupportMessages",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SupportAttachments_SupportMessages_MessageId_RequestId",
                        columns: x => new { x.MessageId, x.RequestId },
                        principalTable: "SupportMessages",
                        principalColumns: new[] { "Id", "RequestId" });
                    table.ForeignKey(
                        name: "FK_SupportAttachments_SupportRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "SupportRequests",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WorkflowStages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequiredPermission = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowStages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkflowStages_WorkflowDefinitions_WorkflowId",
                        column: x => x.WorkflowId,
                        principalTable: "WorkflowDefinitions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CatalogSourceSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LegacyId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    JsonPointer = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ContentHash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TicketServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LegacyParentId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ResolutionState = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogSourceSnapshots", x => x.Id);
                    table.CheckConstraint("CK_CatalogSourceSnapshots_PayloadJson", "ISJSON([PayloadJson]) = 1");
                    table.ForeignKey(
                        name: "FK_CatalogSourceSnapshots_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CatalogSourceSnapshots_CatalogServices_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "CatalogServices",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CatalogSourceSnapshots_CatalogSources_SourceId",
                        column: x => x.SourceId,
                        principalTable: "CatalogSources",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CatalogSourceSnapshots_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_CatalogSourceSnapshots_TicketServices_TicketServiceId",
                        column: x => x.TicketServiceId,
                        principalTable: "TicketServices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "DynamicFormOptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DynamicFormOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DynamicFormOptions_DynamicFormFields_FieldId",
                        column: x => x.FieldId,
                        principalTable: "DynamicFormFields",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PaymentProviderEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Provider = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PayloadHash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                    SignatureVerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentProviderEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentProviderEvents_PaymentTransactions_TransactionId",
                        column: x => x.TransactionId,
                        principalTable: "PaymentTransactions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ApplicationProfileSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    City = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EducationLevel = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    University = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Major = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    GraduationYear = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Gpa = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EmploymentStatus = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    YearsExperience = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Skills = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LinkedInUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    PortfolioUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    ProfessionalSummary = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CvMediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationProfileSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationProfileSnapshots_JobApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "JobApplications",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ApplicationProfileSnapshots_MediaAssets_CvMediaId",
                        column: x => x.CvMediaId,
                        principalTable: "MediaAssets",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "JobInterviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    InterviewerId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Round = table.Column<int>(type: "int", nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Mode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Location = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Confirmation = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CandidateMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PrivateEvaluation = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobInterviews", x => x.Id);
                    table.CheckConstraint("CK_JobInterviews_Values", "[EndsAt] > [StartsAt] AND [Round] > 0");
                    table.ForeignKey(
                        name: "FK_JobInterviews_AspNetUsers_InterviewerId",
                        column: x => x.InterviewerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_JobInterviews_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_JobInterviews_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_JobInterviews_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_JobInterviews_JobApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "JobApplications",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_JobInterviews_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "JobOffers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Terms = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EmploymentStatus = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RespondedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobOffers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobOffers_JobApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "JobApplications",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "RecruitmentApplicationEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CandidateMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PrivateDetail = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecruitmentApplicationEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecruitmentApplicationEvents_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RecruitmentApplicationEvents_JobApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "JobApplications",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "RecruitmentExams",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DeadlineAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DurationMinutes = table.Column<int>(type: "int", nullable: false),
                    MaxScore = table.Column<int>(type: "int", nullable: false),
                    PassScore = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Score = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    RevealScore = table.Column<bool>(type: "bit", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TimedOut = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecruitmentExams", x => x.Id);
                    table.CheckConstraint("CK_RecruitmentExams_Values", "[DeadlineAt] > [StartsAt] AND [DurationMinutes] BETWEEN 5 AND 240 AND [MaxScore] BETWEEN 10 AND 1000 AND [PassScore] BETWEEN 1 AND [MaxScore]");
                    table.ForeignKey(
                        name: "FK_RecruitmentExams_JobApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "JobApplications",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ApplicationAnswers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VacancyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Answer = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationAnswers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationAnswers_JobApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "JobApplications",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ApplicationAnswers_JobVacancies_VacancyId",
                        column: x => x.VacancyId,
                        principalTable: "JobVacancies",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ApplicationAnswers_VacancyQuestions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "VacancyQuestions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ReviewAccessibilityFeatures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeatureKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewAccessibilityFeatures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReviewAccessibilityFeatures_VisitReviews_ReviewId",
                        column: x => x.ReviewId,
                        principalTable: "VisitReviews",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ReviewModerationEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewModerationEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReviewModerationEvents_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ReviewModerationEvents_VisitReviews_ReviewId",
                        column: x => x.ReviewId,
                        principalTable: "VisitReviews",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "NavigationEdges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NavigationVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromNodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToNodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Instruction = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Distance = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    Accessible = table.Column<bool>(type: "bit", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NavigationEdges", x => x.Id);
                    table.CheckConstraint("CK_NavigationEdges_Values", "[FromNodeId] <> [ToNodeId] AND ([Distance] IS NULL OR [Distance] >= 0)");
                    table.ForeignKey(
                        name: "FK_NavigationEdges_NavigationNodes_FromNodeId",
                        column: x => x.FromNodeId,
                        principalTable: "NavigationNodes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_NavigationEdges_NavigationNodes_FromNodeId_NavigationVersionId",
                        columns: x => new { x.FromNodeId, x.NavigationVersionId },
                        principalTable: "NavigationNodes",
                        principalColumns: new[] { "Id", "NavigationVersionId" });
                    table.ForeignKey(
                        name: "FK_NavigationEdges_NavigationNodes_ToNodeId",
                        column: x => x.ToNodeId,
                        principalTable: "NavigationNodes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_NavigationEdges_NavigationNodes_ToNodeId_NavigationVersionId",
                        columns: x => new { x.ToNodeId, x.NavigationVersionId },
                        principalTable: "NavigationNodes",
                        principalColumns: new[] { "Id", "NavigationVersionId" });
                    table.ForeignKey(
                        name: "FK_NavigationEdges_NavigationVersions_NavigationVersionId",
                        column: x => x.NavigationVersionId,
                        principalTable: "NavigationVersions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "NavigationJourneySteps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JourneyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Position = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NavigationJourneySteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NavigationJourneySteps_NavigationJourneys_JourneyId",
                        column: x => x.JourneyId,
                        principalTable: "NavigationJourneys",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_NavigationJourneySteps_NavigationNodes_NodeId",
                        column: x => x.NodeId,
                        principalTable: "NavigationNodes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "HistoricalServiceActors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TicketServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActorKind = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    VerifiedUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    SourceSnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HistoricalServiceActors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HistoricalServiceActors_AspNetUsers_VerifiedUserId",
                        column: x => x.VerifiedUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_HistoricalServiceActors_CatalogSourceSnapshots_SourceSnapshotId",
                        column: x => x.SourceSnapshotId,
                        principalTable: "CatalogSourceSnapshots",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_HistoricalServiceActors_TicketServices_TicketServiceId",
                        column: x => x.TicketServiceId,
                        principalTable: "TicketServices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "UnresolvedCatalogBranches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceSnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    LegacyOrganizationId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ResolvedBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnresolvedCatalogBranches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnresolvedCatalogBranches_Branches_ResolvedBranchId",
                        column: x => x.ResolvedBranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnresolvedCatalogBranches_CatalogSourceSnapshots_SourceSnapshotId",
                        column: x => x.SourceSnapshotId,
                        principalTable: "CatalogSourceSnapshots",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UnresolvedCatalogBranches_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "InterviewEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InterviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CandidateMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PrivateDetail = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InterviewEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InterviewEvents_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_InterviewEvents_JobInterviews_InterviewId",
                        column: x => x.InterviewId,
                        principalTable: "JobInterviews",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "InterviewMeetings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InterviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ProviderReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ProtectedJoinUrl = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InterviewMeetings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InterviewMeetings_JobInterviews_InterviewId",
                        column: x => x.InterviewId,
                        principalTable: "JobInterviews",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "InterviewSupport",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InterviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InterviewSupport", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InterviewSupport_JobInterviews_InterviewId",
                        column: x => x.InterviewId,
                        principalTable: "JobInterviews",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "JobOfferEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OfferId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobOfferEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobOfferEvents_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_JobOfferEvents_JobOffers_OfferId",
                        column: x => x.OfferId,
                        principalTable: "JobOffers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ExamEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamEvents_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ExamEvents_RecruitmentExams_ExamId",
                        column: x => x.ExamId,
                        principalTable: "RecruitmentExams",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ExamQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Points = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamQuestions", x => x.Id);
                    table.CheckConstraint("CK_ExamQuestions_Values", "[Points] > 0");
                    table.ForeignKey(
                        name: "FK_ExamQuestions_RecruitmentExams_ExamId",
                        column: x => x.ExamId,
                        principalTable: "RecruitmentExams",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ExamOptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsCorrect = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamOptions", x => x.Id);
                    table.UniqueConstraint("AK_ExamOptions_Id_QuestionId", x => new { x.Id, x.QuestionId });
                    table.ForeignKey(
                        name: "FK_ExamOptions_ExamQuestions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "ExamQuestions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ExamAnswers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SavedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamAnswers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamAnswers_ExamOptions_OptionId",
                        column: x => x.OptionId,
                        principalTable: "ExamOptions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ExamAnswers_ExamOptions_OptionId_QuestionId",
                        columns: x => new { x.OptionId, x.QuestionId },
                        principalTable: "ExamOptions",
                        principalColumns: new[] { "Id", "QuestionId" });
                    table.ForeignKey(
                        name: "FK_ExamAnswers_ExamQuestions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "ExamQuestions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityFeatures_Code",
                table: "AccessibilityFeatures",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityFeatures_CreatedAt",
                table: "AccessibilityFeatures",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityReportEvents_ActorId",
                table: "AccessibilityReportEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityReportEvents_CreatedAt",
                table: "AccessibilityReportEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityReportEvents_ReportId_CreatedAt",
                table: "AccessibilityReportEvents",
                columns: new[] { "ReportId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityReportMedia_CreatedAt",
                table: "AccessibilityReportMedia",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityReportMedia_MediaAssetId",
                table: "AccessibilityReportMedia",
                column: "MediaAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityReportMedia_ReportId_MediaAssetId",
                table: "AccessibilityReportMedia",
                columns: new[] { "ReportId", "MediaAssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityReports_BookingId",
                table: "AccessibilityReports",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityReports_BranchId_State",
                table: "AccessibilityReports",
                columns: new[] { "BranchId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityReports_CreatedAt",
                table: "AccessibilityReports",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityReports_ReviewedById",
                table: "AccessibilityReports",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_AccessibilityReports_UserId_CreatedAt",
                table: "AccessibilityReports",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AccountSecurityStates_CreatedAt",
                table: "AccountSecurityStates",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AccountSecurityStates_UserId",
                table: "AccountSecurityStates",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountSessions_CreatedAt",
                table: "AccountSessions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AccountSessions_ExpiresAt",
                table: "AccountSessions",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_AccountSessions_HandleHash",
                table: "AccountSessions",
                column: "HandleHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountSessions_UserId_RevokedAt",
                table: "AccountSessions",
                columns: new[] { "UserId", "RevokedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminNotifications_CreatedAt",
                table: "AdminNotifications",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AdminNotifications_RecipientId_CreatedAt",
                table: "AdminNotifications",
                columns: new[] { "RecipientId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AiAnalysisJobs_BranchId_CreatedAt",
                table: "AiAnalysisJobs",
                columns: new[] { "BranchId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AiAnalysisJobs_CreatedAt",
                table: "AiAnalysisJobs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AiAnalysisJobs_ProviderConfigurationId",
                table: "AiAnalysisJobs",
                column: "ProviderConfigurationId");

            migrationBuilder.CreateIndex(
                name: "IX_AiAnalysisJobs_UserId_CreatedAt",
                table: "AiAnalysisJobs",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AiPromptTemplates_CreatedAt",
                table: "AiPromptTemplates",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AiPromptTemplates_Key_Language",
                table: "AiPromptTemplates",
                columns: new[] { "Key", "Language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AiPromptTemplates_ProviderConfigurationId",
                table: "AiPromptTemplates",
                column: "ProviderConfigurationId");

            migrationBuilder.CreateIndex(
                name: "IX_AiProviderConfigurations_CreatedAt",
                table: "AiProviderConfigurations",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AiProviderConfigurations_Provider",
                table: "AiProviderConfigurations",
                column: "Provider",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnnouncementReads_AnnouncementId_UserId",
                table: "AnnouncementReads",
                columns: new[] { "AnnouncementId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnnouncementReads_CreatedAt",
                table: "AnnouncementReads",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AnnouncementReads_UserId",
                table: "AnnouncementReads",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_CreatedAt",
                table: "Announcements",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_CreatedById",
                table: "Announcements",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_Announcements_Enabled_StartsAt_EndsAt",
                table: "Announcements",
                columns: new[] { "Enabled", "StartsAt", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAnswers_ApplicationId_QuestionId",
                table: "ApplicationAnswers",
                columns: new[] { "ApplicationId", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAnswers_CreatedAt",
                table: "ApplicationAnswers",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAnswers_QuestionId",
                table: "ApplicationAnswers",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAnswers_VacancyId",
                table: "ApplicationAnswers",
                column: "VacancyId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationProfileSnapshots_ApplicationId",
                table: "ApplicationProfileSnapshots",
                column: "ApplicationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationProfileSnapshots_CreatedAt",
                table: "ApplicationProfileSnapshots",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationProfileSnapshots_CvMediaId",
                table: "ApplicationProfileSnapshots",
                column: "CvMediaId");

            migrationBuilder.CreateIndex(
                name: "IX_AutomationDefinitions_CreatedAt",
                table: "AutomationDefinitions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AutomationDefinitions_Trigger_Enabled",
                table: "AutomationDefinitions",
                columns: new[] { "Trigger", "Enabled" });

            migrationBuilder.CreateIndex(
                name: "IX_AutomationRuns_CreatedAt",
                table: "AutomationRuns",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AutomationRuns_DefinitionId_CreatedAt",
                table: "AutomationRuns",
                columns: new[] { "DefinitionId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BranchAccessibilityAssessments_BranchId_CreatedAt",
                table: "BranchAccessibilityAssessments",
                columns: new[] { "BranchId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BranchAccessibilityAssessments_CreatedAt",
                table: "BranchAccessibilityAssessments",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_BranchAccessibilityAssessments_VerifiedById",
                table: "BranchAccessibilityAssessments",
                column: "VerifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_BranchFacilities_BranchId_FeatureId",
                table: "BranchFacilities",
                columns: new[] { "BranchId", "FeatureId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BranchFacilities_CreatedAt",
                table: "BranchFacilities",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_BranchFacilities_EvidenceMediaId",
                table: "BranchFacilities",
                column: "EvidenceMediaId");

            migrationBuilder.CreateIndex(
                name: "IX_BranchFacilities_FeatureId",
                table: "BranchFacilities",
                column: "FeatureId");

            migrationBuilder.CreateIndex(
                name: "IX_BranchFacilities_VerifiedById",
                table: "BranchFacilities",
                column: "VerifiedById");

            migrationBuilder.CreateIndex(
                name: "IX_BranchFloors_BranchId_Key",
                table: "BranchFloors",
                columns: new[] { "BranchId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BranchFloors_CreatedAt",
                table: "BranchFloors",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_BranchMedia_BranchId_MediaAssetId",
                table: "BranchMedia",
                columns: new[] { "BranchId", "MediaAssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BranchMedia_BranchId_Position",
                table: "BranchMedia",
                columns: new[] { "BranchId", "Position" });

            migrationBuilder.CreateIndex(
                name: "IX_BranchMedia_CreatedAt",
                table: "BranchMedia",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_BranchMedia_MediaAssetId",
                table: "BranchMedia",
                column: "MediaAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_BranchReviewDecisions_ActorId",
                table: "BranchReviewDecisions",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_BranchReviewDecisions_BranchId_CreatedAt",
                table: "BranchReviewDecisions",
                columns: new[] { "BranchId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BranchReviewDecisions_CreatedAt",
                table: "BranchReviewDecisions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_BranchTranslations_BranchId_Language",
                table: "BranchTranslations",
                columns: new[] { "BranchId", "Language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BranchTranslations_CreatedAt",
                table: "BranchTranslations",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRules_CreatedAt",
                table: "BusinessRules",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRules_EntityType_Enabled",
                table: "BusinessRules",
                columns: new[] { "EntityType", "Enabled" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogImportBatches_ApprovedById",
                table: "CatalogImportBatches",
                column: "ApprovedById");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogImportBatches_CreatedAt",
                table: "CatalogImportBatches",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogImportBatches_Reference",
                table: "CatalogImportBatches",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSources_BatchId",
                table: "CatalogSources",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSources_CreatedAt",
                table: "CatalogSources",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSourceSnapshots_BranchId",
                table: "CatalogSourceSnapshots",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSourceSnapshots_CreatedAt",
                table: "CatalogSourceSnapshots",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSourceSnapshots_Kind_LegacyId",
                table: "CatalogSourceSnapshots",
                columns: new[] { "Kind", "LegacyId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSourceSnapshots_OrganizationId",
                table: "CatalogSourceSnapshots",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSourceSnapshots_ResolutionState",
                table: "CatalogSourceSnapshots",
                column: "ResolutionState");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSourceSnapshots_ServiceId",
                table: "CatalogSourceSnapshots",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSourceSnapshots_SourceId_Kind_LegacyId_ContentHash",
                table: "CatalogSourceSnapshots",
                columns: new[] { "SourceId", "Kind", "LegacyId", "ContentHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogSourceSnapshots_TicketServiceId",
                table: "CatalogSourceSnapshots",
                column: "TicketServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_ConfigurationVersions_AuthorId",
                table: "ConfigurationVersions",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_ConfigurationVersions_CreatedAt",
                table: "ConfigurationVersions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ConfigurationVersions_ResourceType_ResourceKey_Number",
                table: "ConfigurationVersions",
                columns: new[] { "ResourceType", "ResourceKey", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContentEntries_CreatedAt",
                table: "ContentEntries",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ContentEntries_Route_Language_Key",
                table: "ContentEntries",
                columns: new[] { "Route", "Language", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryOutbox_CreatedAt",
                table: "DeliveryOutbox",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryOutbox_RecipientUserId",
                table: "DeliveryOutbox",
                column: "RecipientUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryOutbox_State_NextAttemptAt",
                table: "DeliveryOutbox",
                columns: new[] { "State", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryOutbox_TemplateId",
                table: "DeliveryOutbox",
                column: "TemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_DynamicFormDefinitions_CreatedAt",
                table: "DynamicFormDefinitions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DynamicFormDefinitions_Route",
                table: "DynamicFormDefinitions",
                column: "Route",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DynamicFormFields_CreatedAt",
                table: "DynamicFormFields",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DynamicFormFields_FormId_Key",
                table: "DynamicFormFields",
                columns: new[] { "FormId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DynamicFormFields_FormId_Position",
                table: "DynamicFormFields",
                columns: new[] { "FormId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DynamicFormOptions_CreatedAt",
                table: "DynamicFormOptions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DynamicFormOptions_FieldId_Position",
                table: "DynamicFormOptions",
                columns: new[] { "FieldId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamAnswers_CreatedAt",
                table: "ExamAnswers",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ExamAnswers_OptionId_QuestionId",
                table: "ExamAnswers",
                columns: new[] { "OptionId", "QuestionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamAnswers_QuestionId",
                table: "ExamAnswers",
                column: "QuestionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamEvents_ActorId",
                table: "ExamEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamEvents_CreatedAt",
                table: "ExamEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ExamEvents_ExamId_CreatedAt",
                table: "ExamEvents",
                columns: new[] { "ExamId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamOptions_CreatedAt",
                table: "ExamOptions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ExamOptions_QuestionId_Position",
                table: "ExamOptions",
                columns: new[] { "QuestionId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamQuestions_CreatedAt",
                table: "ExamQuestions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ExamQuestions_ExamId_Position",
                table: "ExamQuestions",
                columns: new[] { "ExamId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FeatureFlags_CreatedAt",
                table: "FeatureFlags",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FeatureFlags_Key",
                table: "FeatureFlags",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HistoricalServiceActors_CreatedAt",
                table: "HistoricalServiceActors",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_HistoricalServiceActors_SourceSnapshotId",
                table: "HistoricalServiceActors",
                column: "SourceSnapshotId");

            migrationBuilder.CreateIndex(
                name: "IX_HistoricalServiceActors_TicketServiceId",
                table: "HistoricalServiceActors",
                column: "TicketServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_HistoricalServiceActors_VerifiedUserId",
                table: "HistoricalServiceActors",
                column: "VerifiedUserId");

            migrationBuilder.CreateIndex(
                name: "IX_InterviewEvents_ActorId",
                table: "InterviewEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_InterviewEvents_CreatedAt",
                table: "InterviewEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_InterviewEvents_InterviewId_CreatedAt",
                table: "InterviewEvents",
                columns: new[] { "InterviewId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InterviewMeetings_CreatedAt",
                table: "InterviewMeetings",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_InterviewMeetings_InterviewId",
                table: "InterviewMeetings",
                column: "InterviewId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InterviewSupport_CreatedAt",
                table: "InterviewSupport",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_InterviewSupport_InterviewId_Kind",
                table: "InterviewSupport",
                columns: new[] { "InterviewId", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_CreatedAt",
                table: "InvoiceLines",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_InvoiceId_Position",
                table: "InvoiceLines",
                columns: new[] { "InvoiceId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_CreatedAt",
                table: "Invoices",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_Number",
                table: "Invoices",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_OrganizationId_CreatedAt",
                table: "Invoices",
                columns: new[] { "OrganizationId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_SubscriptionId",
                table: "Invoices",
                column: "SubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_JobApplications_CreatedAt",
                table: "JobApplications",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_JobApplications_OrganizationId",
                table: "JobApplications",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_JobApplications_UserId_CreatedAt",
                table: "JobApplications",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_JobApplications_VacancyId_Decision",
                table: "JobApplications",
                columns: new[] { "VacancyId", "Decision" });

            migrationBuilder.CreateIndex(
                name: "IX_JobInterviews_ApplicationId_Round",
                table: "JobInterviews",
                columns: new[] { "ApplicationId", "Round" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobInterviews_BookingId",
                table: "JobInterviews",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_JobInterviews_BranchId",
                table: "JobInterviews",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_JobInterviews_CreatedAt",
                table: "JobInterviews",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_JobInterviews_InterviewerId_StartsAt_EndsAt",
                table: "JobInterviews",
                columns: new[] { "InterviewerId", "StartsAt", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_JobInterviews_OrganizationId",
                table: "JobInterviews",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_JobInterviews_UserId",
                table: "JobInterviews",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_JobOfferEvents_ActorId",
                table: "JobOfferEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_JobOfferEvents_CreatedAt",
                table: "JobOfferEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_JobOfferEvents_OfferId_CreatedAt",
                table: "JobOfferEvents",
                columns: new[] { "OfferId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_JobOffers_ApplicationId_CreatedAt",
                table: "JobOffers",
                columns: new[] { "ApplicationId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_JobOffers_CreatedAt",
                table: "JobOffers",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_JobVacancies_BranchId_OrganizationId",
                table: "JobVacancies",
                columns: new[] { "BranchId", "OrganizationId" });

            migrationBuilder.CreateIndex(
                name: "IX_JobVacancies_CreatedAt",
                table: "JobVacancies",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_JobVacancies_OrganizationId_State",
                table: "JobVacancies",
                columns: new[] { "OrganizationId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_JobVacancies_ReviewedById",
                table: "JobVacancies",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_JobVacancies_State_ClosingDate",
                table: "JobVacancies",
                columns: new[] { "State", "ClosingDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceWindows_CreatedAt",
                table: "MaintenanceWindows",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceWindows_Enabled_StartsAt",
                table: "MaintenanceWindows",
                columns: new[] { "Enabled", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_CreatedAt",
                table: "MediaAssets",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_StorageKey",
                table: "MediaAssets",
                column: "StorageKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_UploadedById",
                table: "MediaAssets",
                column: "UploadedById");

            migrationBuilder.CreateIndex(
                name: "IX_MessageTemplates_CreatedAt",
                table: "MessageTemplates",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_MessageTemplates_Key_Channel_Language",
                table: "MessageTemplates",
                columns: new[] { "Key", "Channel", "Language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NavigationEdges_CreatedAt",
                table: "NavigationEdges",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationEdges_FromNodeId_NavigationVersionId",
                table: "NavigationEdges",
                columns: new[] { "FromNodeId", "NavigationVersionId" });

            migrationBuilder.CreateIndex(
                name: "IX_NavigationEdges_NavigationVersionId_FromNodeId_ToNodeId",
                table: "NavigationEdges",
                columns: new[] { "NavigationVersionId", "FromNodeId", "ToNodeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NavigationEdges_ToNodeId_NavigationVersionId",
                table: "NavigationEdges",
                columns: new[] { "ToNodeId", "NavigationVersionId" });

            migrationBuilder.CreateIndex(
                name: "IX_NavigationJourneys_BookingId",
                table: "NavigationJourneys",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationJourneys_BranchId",
                table: "NavigationJourneys",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationJourneys_CreatedAt",
                table: "NavigationJourneys",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationJourneys_NavigationVersionId",
                table: "NavigationJourneys",
                column: "NavigationVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationJourneys_UserId_StartedAt",
                table: "NavigationJourneys",
                columns: new[] { "UserId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_NavigationJourneySteps_CreatedAt",
                table: "NavigationJourneySteps",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationJourneySteps_JourneyId_Position",
                table: "NavigationJourneySteps",
                columns: new[] { "JourneyId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NavigationJourneySteps_NodeId",
                table: "NavigationJourneySteps",
                column: "NodeId");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationMenuItems_CreatedAt",
                table: "NavigationMenuItems",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationMenuItems_Key_Language",
                table: "NavigationMenuItems",
                columns: new[] { "Key", "Language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NavigationMenuItems_ParentId_Position",
                table: "NavigationMenuItems",
                columns: new[] { "ParentId", "Position" });

            migrationBuilder.CreateIndex(
                name: "IX_NavigationNodes_CreatedAt",
                table: "NavigationNodes",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationNodes_FloorId",
                table: "NavigationNodes",
                column: "FloorId");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationNodes_NavigationVersionId_Key",
                table: "NavigationNodes",
                columns: new[] { "NavigationVersionId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NavigationVersions_BranchId_Number",
                table: "NavigationVersions",
                columns: new[] { "BranchId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NavigationVersions_CreatedAt",
                table: "NavigationVersions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationVersions_CreatedById",
                table: "NavigationVersions",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_NavigationVersions_PublishedById",
                table: "NavigationVersions",
                column: "PublishedById");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDocuments_CreatedAt",
                table: "OrganizationDocuments",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDocuments_MediaAssetId",
                table: "OrganizationDocuments",
                column: "MediaAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDocuments_OrganizationId_State",
                table: "OrganizationDocuments",
                columns: new[] { "OrganizationId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationDocuments_ReviewedById",
                table: "OrganizationDocuments",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationFavorites_CreatedAt",
                table: "OrganizationFavorites",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationFavorites_OrganizationId",
                table: "OrganizationFavorites",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationFavorites_UserId_OrganizationId",
                table: "OrganizationFavorites",
                columns: new[] { "UserId", "OrganizationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationRegistrationDecisions_ActorId",
                table: "OrganizationRegistrationDecisions",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationRegistrationDecisions_CreatedAt",
                table: "OrganizationRegistrationDecisions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationRegistrationDecisions_RequestId_CreatedAt",
                table: "OrganizationRegistrationDecisions",
                columns: new[] { "RequestId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationTranslations_CreatedAt",
                table: "OrganizationTranslations",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationTranslations_OrganizationId_Language",
                table: "OrganizationTranslations",
                columns: new[] { "OrganizationId", "Language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentProviderEvents_CreatedAt",
                table: "PaymentProviderEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentProviderEvents_Provider_ExternalId",
                table: "PaymentProviderEvents",
                columns: new[] { "Provider", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentProviderEvents_TransactionId",
                table: "PaymentProviderEvents",
                column: "TransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_CreatedAt",
                table: "PaymentTransactions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_InvoiceId_CreatedAt",
                table: "PaymentTransactions",
                columns: new[] { "InvoiceId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_Provider_IdempotencyKey",
                table: "PaymentTransactions",
                columns: new[] { "Provider", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_Provider_ProviderReference",
                table: "PaymentTransactions",
                columns: new[] { "Provider", "ProviderReference" },
                unique: true,
                filter: "[ProviderReference] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PermissionDefinitions_Code",
                table: "PermissionDefinitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PermissionDefinitions_CreatedAt",
                table: "PermissionDefinitions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PlaceSubmissions_BranchId",
                table: "PlaceSubmissions",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_PlaceSubmissions_CreatedAt",
                table: "PlaceSubmissions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PlaceSubmissions_ReviewedById",
                table: "PlaceSubmissions",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_PlaceSubmissions_State_CreatedAt",
                table: "PlaceSubmissions",
                columns: new[] { "State", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlaceSubmissions_UserId_CreatedAt",
                table: "PlaceSubmissions",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlanEntitlements_CreatedAt",
                table: "PlanEntitlements",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PlanEntitlements_PlanId_Code",
                table: "PlanEntitlements",
                columns: new[] { "PlanId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlanPrices_CreatedAt",
                table: "PlanPrices",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PlanPrices_PlanId_BillingCycle_Currency",
                table: "PlanPrices",
                columns: new[] { "PlanId", "BillingCycle", "Currency" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSettings_CreatedAt",
                table: "PlatformSettings",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSettings_Key",
                table: "PlatformSettings",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSettings_UpdatedById",
                table: "PlatformSettings",
                column: "UpdatedById");

            migrationBuilder.CreateIndex(
                name: "IX_PrivilegedAccessRequests_CreatedAt",
                table: "PrivilegedAccessRequests",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PrivilegedAccessRequests_RequestedById",
                table: "PrivilegedAccessRequests",
                column: "RequestedById");

            migrationBuilder.CreateIndex(
                name: "IX_PrivilegedAccessRequests_ReviewedById",
                table: "PrivilegedAccessRequests",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_PrivilegedAccessRequests_TargetUserId_State",
                table: "PrivilegedAccessRequests",
                columns: new[] { "TargetUserId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_QueueEntries_BookingId",
                table: "QueueEntries",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_QueueEntries_BranchId_State_JoinedAt",
                table: "QueueEntries",
                columns: new[] { "BranchId", "State", "JoinedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_QueueEntries_CreatedAt",
                table: "QueueEntries",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_QueueEntries_TicketServiceId_BranchId",
                table: "QueueEntries",
                columns: new[] { "TicketServiceId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_QueueEntries_UserId_JoinedAt",
                table: "QueueEntries",
                columns: new[] { "UserId", "JoinedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_QueueEvents_ActorId",
                table: "QueueEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_QueueEvents_CreatedAt",
                table: "QueueEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_QueueEvents_QueueEntryId_CreatedAt",
                table: "QueueEvents",
                columns: new[] { "QueueEntryId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RecruitmentApplicationEvents_ActorId",
                table: "RecruitmentApplicationEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_RecruitmentApplicationEvents_ApplicationId_CreatedAt",
                table: "RecruitmentApplicationEvents",
                columns: new[] { "ApplicationId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RecruitmentApplicationEvents_CreatedAt",
                table: "RecruitmentApplicationEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_RecruitmentExams_ApplicationId_CreatedAt",
                table: "RecruitmentExams",
                columns: new[] { "ApplicationId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RecruitmentExams_CreatedAt",
                table: "RecruitmentExams",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_RecruitmentExams_State_DeadlineAt",
                table: "RecruitmentExams",
                columns: new[] { "State", "DeadlineAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportRuns_CreatedAt",
                table: "ReportRuns",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ReportRuns_MediaAssetId",
                table: "ReportRuns",
                column: "MediaAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportRuns_RequestedById_CreatedAt",
                table: "ReportRuns",
                columns: new[] { "RequestedById", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportRuns_ScheduleId",
                table: "ReportRuns",
                column: "ScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_RequirementDefinitions_CreatedAt",
                table: "RequirementDefinitions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_RequirementDefinitions_EntityType_Key",
                table: "RequirementDefinitions",
                columns: new[] { "EntityType", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewAccessibilityFeatures_CreatedAt",
                table: "ReviewAccessibilityFeatures",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewAccessibilityFeatures_ReviewId_FeatureKey",
                table: "ReviewAccessibilityFeatures",
                columns: new[] { "ReviewId", "FeatureKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewModerationEvents_ActorId",
                table: "ReviewModerationEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewModerationEvents_CreatedAt",
                table: "ReviewModerationEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewModerationEvents_ReviewId_CreatedAt",
                table: "ReviewModerationEvents",
                columns: new[] { "ReviewId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_CreatedAt",
                table: "RolePermissions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_PermissionId",
                table: "RolePermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_RoleId_PermissionId",
                table: "RolePermissions",
                columns: new[] { "RoleId", "PermissionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RuntimeIncidents_Code_OccurredAt",
                table: "RuntimeIncidents",
                columns: new[] { "Code", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RuntimeIncidents_CreatedAt",
                table: "RuntimeIncidents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_RuntimeIncidents_OccurredAt",
                table: "RuntimeIncidents",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledReports_CreatedAt",
                table: "ScheduledReports",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledReports_Enabled_NextRunAt",
                table: "ScheduledReports",
                columns: new[] { "Enabled", "NextRunAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledReports_OwnerId",
                table: "ScheduledReports",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_SecurityEvents_ActorId",
                table: "SecurityEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_SecurityEvents_CreatedAt",
                table: "SecurityEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SecurityEvents_Event_OccurredAt",
                table: "SecurityEvents",
                columns: new[] { "Event", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SecurityEvents_UserId_OccurredAt",
                table: "SecurityEvents",
                columns: new[] { "UserId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAvailability_CreatedAt",
                table: "ServiceAvailability",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAvailability_TicketServiceId_StartsAt_EndsAt",
                table: "ServiceAvailability",
                columns: new[] { "TicketServiceId", "StartsAt", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCategories_Code",
                table: "ServiceCategories",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCategories_CreatedAt",
                table: "ServiceCategories",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCategories_ParentId",
                table: "ServiceCategories",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceFavorites_CreatedAt",
                table: "ServiceFavorites",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceFavorites_ServiceId",
                table: "ServiceFavorites",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceFavorites_UserId_ServiceId",
                table: "ServiceFavorites",
                columns: new[] { "UserId", "ServiceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceTranslations_CreatedAt",
                table: "ServiceTranslations",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceTranslations_ServiceId_Language",
                table: "ServiceTranslations",
                columns: new[] { "ServiceId", "Language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlans_Code",
                table: "SubscriptionPlans",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlans_CreatedAt",
                table: "SubscriptionPlans",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionUsage_CreatedAt",
                table: "SubscriptionUsage",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionUsage_SubscriptionId_Feature_PeriodStart",
                table: "SubscriptionUsage",
                columns: new[] { "SubscriptionId", "Feature", "PeriodStart" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupportAttachments_CreatedAt",
                table: "SupportAttachments",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SupportAttachments_MediaAssetId",
                table: "SupportAttachments",
                column: "MediaAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportAttachments_MessageId_RequestId",
                table: "SupportAttachments",
                columns: new[] { "MessageId", "RequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupportAttachments_RequestId",
                table: "SupportAttachments",
                column: "RequestId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportCaseEvents_ActorId",
                table: "SupportCaseEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportCaseEvents_CreatedAt",
                table: "SupportCaseEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SupportCaseEvents_RequestId_CreatedAt",
                table: "SupportCaseEvents",
                columns: new[] { "RequestId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SupportMessages_ActorId",
                table: "SupportMessages",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportMessages_CreatedAt",
                table: "SupportMessages",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SupportMessages_RequestId_SentAt",
                table: "SupportMessages",
                columns: new[] { "RequestId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TicketServiceClosedDates_CreatedAt",
                table: "TicketServiceClosedDates",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TicketServiceClosedDates_TicketServiceId_Date",
                table: "TicketServiceClosedDates",
                columns: new[] { "TicketServiceId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketServiceFavorites_CreatedAt",
                table: "TicketServiceFavorites",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TicketServiceFavorites_TicketServiceId",
                table: "TicketServiceFavorites",
                column: "TicketServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_TicketServiceFavorites_UserId_TicketServiceId",
                table: "TicketServiceFavorites",
                columns: new[] { "UserId", "TicketServiceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketServiceSpecialHours_CreatedAt",
                table: "TicketServiceSpecialHours",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TicketServiceSpecialHours_TicketServiceId_Date_Position",
                table: "TicketServiceSpecialHours",
                columns: new[] { "TicketServiceId", "Date", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketServiceTranslations_CreatedAt",
                table: "TicketServiceTranslations",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TicketServiceTranslations_TicketServiceId_Language",
                table: "TicketServiceTranslations",
                columns: new[] { "TicketServiceId", "Language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketServiceWeeklyHours_CreatedAt",
                table: "TicketServiceWeeklyHours",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TicketServiceWeeklyHours_TicketServiceId_Day_Position",
                table: "TicketServiceWeeklyHours",
                columns: new[] { "TicketServiceId", "Day", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnresolvedCatalogBranches_CreatedAt",
                table: "UnresolvedCatalogBranches",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_UnresolvedCatalogBranches_LegacyId",
                table: "UnresolvedCatalogBranches",
                column: "LegacyId");

            migrationBuilder.CreateIndex(
                name: "IX_UnresolvedCatalogBranches_OrganizationId",
                table: "UnresolvedCatalogBranches",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_UnresolvedCatalogBranches_ResolvedBranchId",
                table: "UnresolvedCatalogBranches",
                column: "ResolvedBranchId");

            migrationBuilder.CreateIndex(
                name: "IX_UnresolvedCatalogBranches_SourceSnapshotId",
                table: "UnresolvedCatalogBranches",
                column: "SourceSnapshotId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserCareerSkills_CreatedAt",
                table: "UserCareerSkills",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_UserCareerSkills_UserId_Position",
                table: "UserCareerSkills",
                columns: new[] { "UserId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserDisplayPreferences_CreatedAt",
                table: "UserDisplayPreferences",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_UserDisplayPreferences_UserId",
                table: "UserDisplayPreferences",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserRecentPlaces_BranchId",
                table: "UserRecentPlaces",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRecentPlaces_CreatedAt",
                table: "UserRecentPlaces",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_UserRecentPlaces_UserId_BranchId",
                table: "UserRecentPlaces",
                columns: new[] { "UserId", "BranchId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserRecentPlaces_UserId_ViewedAt",
                table: "UserRecentPlaces",
                columns: new[] { "UserId", "ViewedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_VacancyQuestions_CreatedAt",
                table: "VacancyQuestions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_VacancyQuestions_VacancyId_Position",
                table: "VacancyQuestions",
                columns: new[] { "VacancyId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VisitReviews_BookingId_UserId_BranchId",
                table: "VisitReviews",
                columns: new[] { "BookingId", "UserId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_VisitReviews_BranchId_State_CreatedAt",
                table: "VisitReviews",
                columns: new[] { "BranchId", "State", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_VisitReviews_CreatedAt",
                table: "VisitReviews",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_VisitReviews_PhotoMediaId",
                table: "VisitReviews",
                column: "PhotoMediaId");

            migrationBuilder.CreateIndex(
                name: "IX_VisitReviews_ReviewedById",
                table: "VisitReviews",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_VisitReviews_UserId_BookingId",
                table: "VisitReviews",
                columns: new[] { "UserId", "BookingId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowDefinitions_CreatedAt",
                table: "WorkflowDefinitions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowDefinitions_Key",
                table: "WorkflowDefinitions",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowStages_CreatedAt",
                table: "WorkflowStages",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowStages_WorkflowId_Key",
                table: "WorkflowStages",
                columns: new[] { "WorkflowId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowStages_WorkflowId_Position",
                table: "WorkflowStages",
                columns: new[] { "WorkflowId", "Position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Automatic rollback could discard business data. Use a separately approved restoration/forward migration plan.");
        }
    }
}
