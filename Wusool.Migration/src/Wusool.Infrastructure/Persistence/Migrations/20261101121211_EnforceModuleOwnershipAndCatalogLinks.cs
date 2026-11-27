using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnforceModuleOwnershipAndCatalogLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_QueueEntries_BookingId",
                table: "QueueEntries");

            migrationBuilder.DropIndex(
                name: "IX_JobInterviews_BookingId",
                table: "JobInterviews");

            migrationBuilder.DropIndex(
                name: "IX_JobInterviews_BranchId",
                table: "JobInterviews");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_SubscriptionId",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_ApplicationAnswers_QuestionId",
                table: "ApplicationAnswers");

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                table: "TicketServices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "SupportRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OrganizationId",
                table: "SupportRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PlanId",
                table: "Subscriptions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                table: "CatalogServices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_VacancyQuestions_Id_VacancyId",
                table: "VacancyQuestions",
                columns: new[] { "Id", "VacancyId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Subscriptions_Id_OrganizationId",
                table: "Subscriptions",
                columns: new[] { "Id", "OrganizationId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_JobVacancies_Id_OrganizationId",
                table: "JobVacancies",
                columns: new[] { "Id", "OrganizationId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_JobApplications_Id_OrganizationId_UserId",
                table: "JobApplications",
                columns: new[] { "Id", "OrganizationId", "UserId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_JobApplications_Id_VacancyId",
                table: "JobApplications",
                columns: new[] { "Id", "VacancyId" });

            migrationBuilder.CreateIndex(
                name: "IX_TicketServices_CategoryId",
                table: "TicketServices",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportRequests_BranchId_OrganizationId",
                table: "SupportRequests",
                columns: new[] { "BranchId", "OrganizationId" });

            migrationBuilder.CreateIndex(
                name: "IX_SupportRequests_OrganizationId",
                table: "SupportRequests",
                column: "OrganizationId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SupportRequests_BranchScope",
                table: "SupportRequests",
                sql: "[BranchId] IS NULL OR [OrganizationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Subscriptions_PlanId",
                table: "Subscriptions",
                column: "PlanId");

            migrationBuilder.CreateIndex(
                name: "IX_QueueEntries_BookingId_UserId_BranchId",
                table: "QueueEntries",
                columns: new[] { "BookingId", "UserId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_JobInterviews_ApplicationId_OrganizationId_UserId",
                table: "JobInterviews",
                columns: new[] { "ApplicationId", "OrganizationId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_JobInterviews_BookingId_UserId_BranchId",
                table: "JobInterviews",
                columns: new[] { "BookingId", "UserId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_JobInterviews_BranchId_OrganizationId",
                table: "JobInterviews",
                columns: new[] { "BranchId", "OrganizationId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_JobInterviews_VisitBranch",
                table: "JobInterviews",
                sql: "[BookingId] IS NULL OR [BranchId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_JobApplications_VacancyId_OrganizationId",
                table: "JobApplications",
                columns: new[] { "VacancyId", "OrganizationId" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_SubscriptionId_OrganizationId",
                table: "Invoices",
                columns: new[] { "SubscriptionId", "OrganizationId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogServices_CategoryId",
                table: "CatalogServices",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAnswers_ApplicationId_VacancyId",
                table: "ApplicationAnswers",
                columns: new[] { "ApplicationId", "VacancyId" });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAnswers_QuestionId_VacancyId",
                table: "ApplicationAnswers",
                columns: new[] { "QuestionId", "VacancyId" });

            migrationBuilder.AddForeignKey(
                name: "FK_ApplicationAnswers_JobApplications_ApplicationId_VacancyId",
                table: "ApplicationAnswers",
                columns: new[] { "ApplicationId", "VacancyId" },
                principalTable: "JobApplications",
                principalColumns: new[] { "Id", "VacancyId" });

            migrationBuilder.AddForeignKey(
                name: "FK_ApplicationAnswers_VacancyQuestions_QuestionId_VacancyId",
                table: "ApplicationAnswers",
                columns: new[] { "QuestionId", "VacancyId" },
                principalTable: "VacancyQuestions",
                principalColumns: new[] { "Id", "VacancyId" });

            migrationBuilder.AddForeignKey(
                name: "FK_CatalogServices_ServiceCategories_CategoryId",
                table: "CatalogServices",
                column: "CategoryId",
                principalTable: "ServiceCategories",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_Subscriptions_SubscriptionId_OrganizationId",
                table: "Invoices",
                columns: new[] { "SubscriptionId", "OrganizationId" },
                principalTable: "Subscriptions",
                principalColumns: new[] { "Id", "OrganizationId" });

            migrationBuilder.AddForeignKey(
                name: "FK_JobApplications_JobVacancies_VacancyId_OrganizationId",
                table: "JobApplications",
                columns: new[] { "VacancyId", "OrganizationId" },
                principalTable: "JobVacancies",
                principalColumns: new[] { "Id", "OrganizationId" });

            migrationBuilder.AddForeignKey(
                name: "FK_JobInterviews_Bookings_BookingId_UserId_BranchId",
                table: "JobInterviews",
                columns: new[] { "BookingId", "UserId", "BranchId" },
                principalTable: "Bookings",
                principalColumns: new[] { "Id", "UserId", "BranchId" });

            migrationBuilder.AddForeignKey(
                name: "FK_JobInterviews_Branches_BranchId_OrganizationId",
                table: "JobInterviews",
                columns: new[] { "BranchId", "OrganizationId" },
                principalTable: "Branches",
                principalColumns: new[] { "Id", "OrganizationId" });

            migrationBuilder.AddForeignKey(
                name: "FK_JobInterviews_JobApplications_ApplicationId_OrganizationId_UserId",
                table: "JobInterviews",
                columns: new[] { "ApplicationId", "OrganizationId", "UserId" },
                principalTable: "JobApplications",
                principalColumns: new[] { "Id", "OrganizationId", "UserId" });

            migrationBuilder.AddForeignKey(
                name: "FK_QueueEntries_Bookings_BookingId_UserId_BranchId",
                table: "QueueEntries",
                columns: new[] { "BookingId", "UserId", "BranchId" },
                principalTable: "Bookings",
                principalColumns: new[] { "Id", "UserId", "BranchId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Subscriptions_SubscriptionPlans_PlanId",
                table: "Subscriptions",
                column: "PlanId",
                principalTable: "SubscriptionPlans",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_SupportRequests_Branches_BranchId_OrganizationId",
                table: "SupportRequests",
                columns: new[] { "BranchId", "OrganizationId" },
                principalTable: "Branches",
                principalColumns: new[] { "Id", "OrganizationId" });

            migrationBuilder.AddForeignKey(
                name: "FK_SupportRequests_Organizations_OrganizationId",
                table: "SupportRequests",
                column: "OrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TicketServices_ServiceCategories_CategoryId",
                table: "TicketServices",
                column: "CategoryId",
                principalTable: "ServiceCategories",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Automatic rollback could discard business data. Use a separately approved restoration/forward migration plan.");
        }
    }
}
