using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ManagementHoursTicketServicesAndOrganizationNotices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ContactEmail",
                table: "Organizations",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreatedByUserId",
                table: "Organizations",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "CreationHash",
                table: "Organizations",
                type: "binary(32)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreationKey",
                table: "Organizations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GooglePlaceId",
                table: "Organizations",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Governorate",
                table: "Organizations",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Latitude",
                table: "Organizations",
                type: "decimal(10,7)",
                precision: 10,
                scale: 7,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Longitude",
                table: "Organizations",
                type: "decimal(10,7)",
                precision: 10,
                scale: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "Organizations",
                type: "nvarchar(max)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RepresentativeUserId",
                table: "Organizations",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Website",
                table: "Organizations",
                type: "nvarchar(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ApprovedAt",
                table: "Branches",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AssistanceCapacity",
                table: "Branches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "BookingEnabled",
                table: "Branches",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Capacity",
                table: "Branches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Branches",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                table: "Branches",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreatedByUserId",
                table: "Branches",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "CreationHash",
                table: "Branches",
                type: "binary(32)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreationKey",
                table: "Branches",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Branches",
                type: "nvarchar(max)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DetailsComplete",
                table: "Branches",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "District",
                table: "Branches",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "Branches",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GooglePlaceId",
                table: "Branches",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Governorate",
                table: "Branches",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "HoursRevision",
                table: "Branches",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<int>(
                name: "MaxAdvanceDays",
                table: "Branches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MinAdvanceMinutes",
                table: "Branches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OperatingScheduleId",
                table: "Branches",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PendingHoldMinutes",
                table: "Branches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "Branches",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "Branches",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAt",
                table: "Branches",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Reason",
                table: "AuditEvents",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BranchDeclaredServices",
                columns: table => new
                {
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchDeclaredServices", x => new { x.BranchId, x.Position });
                    table.ForeignKey(
                        name: "FK_BranchDeclaredServices_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OperatingSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ContentHash = table.Column<byte[]>(type: "binary(32)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperatingSchedules", x => x.Id);
                    table.UniqueConstraint("AK_OperatingSchedules_Id_BranchId", x => new { x.Id, x.BranchId });
                    table.ForeignKey(
                        name: "FK_OperatingSchedules_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OperatingSchedules_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OrganizationNotifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Type = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(max)", maxLength: 10000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationNotifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationNotifications_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OrganizationNotifications_Branches_BranchId_OrganizationId",
                        columns: x => new { x.BranchId, x.OrganizationId },
                        principalTable: "Branches",
                        principalColumns: new[] { "Id", "OrganizationId" });
                    table.ForeignKey(
                        name: "FK_OrganizationNotifications_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketServices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Instructions = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DurationMinutes = table.Column<int>(type: "int", nullable: true),
                    Capacity = table.Column<int>(type: "int", nullable: true),
                    BufferMinutes = table.Column<int>(type: "int", nullable: true),
                    Active = table.Column<bool>(type: "bit", nullable: false),
                    Available = table.Column<bool>(type: "bit", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    IsRemoved = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    VerificationStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    VerifiedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Fee = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: true),
                    ConfiguredById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ConfiguredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketServices", x => x.Id);
                    table.UniqueConstraint("AK_TicketServices_Id_BranchId", x => new { x.Id, x.BranchId });
                    table.CheckConstraint("CK_TicketServices_Buffer", "[BufferMinutes] IS NULL OR [BufferMinutes] BETWEEN 0 AND 120");
                    table.CheckConstraint("CK_TicketServices_Capacity", "[Capacity] IS NULL OR [Capacity] BETWEEN 1 AND 100");
                    table.CheckConstraint("CK_TicketServices_Duration", "[DurationMinutes] IS NULL OR [DurationMinutes] BETWEEN 15 AND 120");
                    table.CheckConstraint("CK_TicketServices_Fee", "[Fee] IS NULL OR [Fee] >= 0");
                    table.ForeignKey(
                        name: "FK_TicketServices_AspNetUsers_ConfiguredById",
                        column: x => x.ConfiguredById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TicketServices_AspNetUsers_VerifiedById",
                        column: x => x.VerifiedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TicketServices_Branches_BranchId_OrganizationId",
                        columns: x => new { x.BranchId, x.OrganizationId },
                        principalTable: "Branches",
                        principalColumns: new[] { "Id", "OrganizationId" });
                });

            migrationBuilder.CreateTable(
                name: "ClosedDates",
                columns: table => new
                {
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClosedDates", x => new { x.ScheduleId, x.Date });
                    table.ForeignKey(
                        name: "FK_ClosedDates_OperatingSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "OperatingSchedules",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "HoursChangeRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProposedScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BeforeScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BaseHoursRevision = table.Column<long>(type: "bigint", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RequestedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReviewedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HoursChangeRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HoursChangeRequests_AspNetUsers_RequestedById",
                        column: x => x.RequestedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_HoursChangeRequests_AspNetUsers_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_HoursChangeRequests_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_HoursChangeRequests_OperatingSchedules_BeforeScheduleId_BranchId",
                        columns: x => new { x.BeforeScheduleId, x.BranchId },
                        principalTable: "OperatingSchedules",
                        principalColumns: new[] { "Id", "BranchId" });
                    table.ForeignKey(
                        name: "FK_HoursChangeRequests_OperatingSchedules_ProposedScheduleId_BranchId",
                        columns: x => new { x.ProposedScheduleId, x.BranchId },
                        principalTable: "OperatingSchedules",
                        principalColumns: new[] { "Id", "BranchId" });
                });

            migrationBuilder.CreateTable(
                name: "SpecialHours",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    IsClosed = table.Column<bool>(type: "bit", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecialHours", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SpecialHours_OperatingSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "OperatingSchedules",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WeeklyHours",
                columns: table => new
                {
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Day = table.Column<int>(type: "int", nullable: false),
                    IsOpen = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WeeklyHours", x => new { x.ScheduleId, x.Day });
                    table.CheckConstraint("CK_WeeklyHours_Day", "[Day] BETWEEN 0 AND 6");
                    table.ForeignKey(
                        name: "FK_WeeklyHours_OperatingSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "OperatingSchedules",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketRequiredDocuments",
                columns: table => new
                {
                    TicketServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketRequiredDocuments", x => new { x.TicketServiceId, x.Position });
                    table.ForeignKey(
                        name: "FK_TicketRequiredDocuments_TicketServices_TicketServiceId",
                        column: x => x.TicketServiceId,
                        principalTable: "TicketServices",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SpecialOperatingPeriods",
                columns: table => new
                {
                    SpecialHoursId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    OpenMinute = table.Column<int>(type: "int", nullable: false),
                    CloseMinute = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecialOperatingPeriods", x => new { x.SpecialHoursId, x.Position });
                    table.CheckConstraint("CK_SpecialOperatingPeriods_Time", "[OpenMinute] >= 0 AND [CloseMinute] <= 1439 AND [CloseMinute] > [OpenMinute]");
                    table.ForeignKey(
                        name: "FK_SpecialOperatingPeriods_SpecialHours_SpecialHoursId",
                        column: x => x.SpecialHoursId,
                        principalTable: "SpecialHours",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OperatingPeriods",
                columns: table => new
                {
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Day = table.Column<int>(type: "int", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    OpenMinute = table.Column<int>(type: "int", nullable: false),
                    CloseMinute = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperatingPeriods", x => new { x.ScheduleId, x.Day, x.Position });
                    table.CheckConstraint("CK_OperatingPeriods_Time", "[OpenMinute] >= 0 AND [CloseMinute] <= 1439 AND [CloseMinute] > [OpenMinute]");
                    table.ForeignKey(
                        name: "FK_OperatingPeriods_WeeklyHours_ScheduleId_Day",
                        columns: x => new { x.ScheduleId, x.Day },
                        principalTable: "WeeklyHours",
                        principalColumns: new[] { "ScheduleId", "Day" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_CreatedByUserId_CreationKey",
                table: "Organizations",
                columns: new[] { "CreatedByUserId", "CreationKey" },
                unique: true,
                filter: "[CreatedByUserId] IS NOT NULL AND [CreationKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_RepresentativeUserId",
                table: "Organizations",
                column: "RepresentativeUserId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationMemberships_UserId",
                table: "OrganizationMemberships",
                column: "UserId",
                unique: true,
                filter: "[Active] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_CreatedByUserId_CreationKey",
                table: "Branches",
                columns: new[] { "CreatedByUserId", "CreationKey" },
                unique: true,
                filter: "[CreatedByUserId] IS NOT NULL AND [CreationKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_OperatingScheduleId_Id",
                table: "Branches",
                columns: new[] { "OperatingScheduleId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_HoursChangeRequests_BeforeScheduleId_BranchId",
                table: "HoursChangeRequests",
                columns: new[] { "BeforeScheduleId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_HoursChangeRequests_BranchId",
                table: "HoursChangeRequests",
                column: "BranchId",
                unique: true,
                filter: "[Status] = 'pending'");

            migrationBuilder.CreateIndex(
                name: "IX_HoursChangeRequests_ProposedScheduleId_BranchId",
                table: "HoursChangeRequests",
                columns: new[] { "ProposedScheduleId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_HoursChangeRequests_RequestedById",
                table: "HoursChangeRequests",
                column: "RequestedById");

            migrationBuilder.CreateIndex(
                name: "IX_HoursChangeRequests_ReviewedById",
                table: "HoursChangeRequests",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_OperatingSchedules_BranchId",
                table: "OperatingSchedules",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_OperatingSchedules_CreatedById",
                table: "OperatingSchedules",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationNotifications_BranchId_OrganizationId",
                table: "OrganizationNotifications",
                columns: new[] { "BranchId", "OrganizationId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationNotifications_CreatedById",
                table: "OrganizationNotifications",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationNotifications_OrganizationId_IsDeleted_CreatedAt_Id",
                table: "OrganizationNotifications",
                columns: new[] { "OrganizationId", "IsDeleted", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SpecialHours_ScheduleId_Date",
                table: "SpecialHours",
                columns: new[] { "ScheduleId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketServices_BranchId_IsRemoved_Active_IsPublished",
                table: "TicketServices",
                columns: new[] { "BranchId", "IsRemoved", "Active", "IsPublished" });

            migrationBuilder.CreateIndex(
                name: "IX_TicketServices_BranchId_OrganizationId",
                table: "TicketServices",
                columns: new[] { "BranchId", "OrganizationId" });

            migrationBuilder.CreateIndex(
                name: "IX_TicketServices_ConfiguredById",
                table: "TicketServices",
                column: "ConfiguredById");

            migrationBuilder.CreateIndex(
                name: "IX_TicketServices_VerifiedById",
                table: "TicketServices",
                column: "VerifiedById");

            migrationBuilder.AddForeignKey(
                name: "FK_Branches_AspNetUsers_CreatedByUserId",
                table: "Branches",
                column: "CreatedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Branches_OperatingSchedules_OperatingScheduleId_Id",
                table: "Branches",
                columns: new[] { "OperatingScheduleId", "Id" },
                principalTable: "OperatingSchedules",
                principalColumns: new[] { "Id", "BranchId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Organizations_AspNetUsers_CreatedByUserId",
                table: "Organizations",
                column: "CreatedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Organizations_AspNetUsers_RepresentativeUserId",
                table: "Organizations",
                column: "RepresentativeUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Branches_AspNetUsers_CreatedByUserId",
                table: "Branches");

            migrationBuilder.DropForeignKey(
                name: "FK_Branches_OperatingSchedules_OperatingScheduleId_Id",
                table: "Branches");

            migrationBuilder.DropForeignKey(
                name: "FK_Organizations_AspNetUsers_CreatedByUserId",
                table: "Organizations");

            migrationBuilder.DropForeignKey(
                name: "FK_Organizations_AspNetUsers_RepresentativeUserId",
                table: "Organizations");

            migrationBuilder.DropTable(
                name: "BranchDeclaredServices");

            migrationBuilder.DropTable(
                name: "ClosedDates");

            migrationBuilder.DropTable(
                name: "HoursChangeRequests");

            migrationBuilder.DropTable(
                name: "OperatingPeriods");

            migrationBuilder.DropTable(
                name: "OrganizationNotifications");

            migrationBuilder.DropTable(
                name: "SpecialOperatingPeriods");

            migrationBuilder.DropTable(
                name: "TicketRequiredDocuments");

            migrationBuilder.DropTable(
                name: "WeeklyHours");

            migrationBuilder.DropTable(
                name: "SpecialHours");

            migrationBuilder.DropTable(
                name: "TicketServices");

            migrationBuilder.DropTable(
                name: "OperatingSchedules");

            migrationBuilder.DropIndex(
                name: "IX_Organizations_CreatedByUserId_CreationKey",
                table: "Organizations");

            migrationBuilder.DropIndex(
                name: "IX_Organizations_RepresentativeUserId",
                table: "Organizations");

            migrationBuilder.DropIndex(
                name: "IX_OrganizationMemberships_UserId",
                table: "OrganizationMemberships");

            migrationBuilder.DropIndex(
                name: "IX_Branches_CreatedByUserId_CreationKey",
                table: "Branches");

            migrationBuilder.DropIndex(
                name: "IX_Branches_OperatingScheduleId_Id",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "ContactEmail",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "CreationHash",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "CreationKey",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "GooglePlaceId",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Governorate",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "RepresentativeUserId",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Website",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "AssistanceCapacity",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "BookingEnabled",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "Capacity",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "CreationHash",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "CreationKey",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "DetailsComplete",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "District",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "GooglePlaceId",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "Governorate",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "HoursRevision",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "MaxAdvanceDays",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "MinAdvanceMinutes",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "OperatingScheduleId",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "PendingHoldMinutes",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "Phone",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "Reason",
                table: "AuditEvents");
        }
    }
}
