using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Drops eight tables that were empty and never read or written by any code, view, trigger or
    /// navigation (database audit 2026-11-19). No kept table has a foreign key to them; their own
    /// foreign keys go with them. Down cannot recreate them: restore
    /// Wusool_Dev-20261119-before-unused-tables.bak instead.
    /// </summary>
    [DbContext(typeof(WusoolDbContext))]
    [Migration("20261119090000_RetireUnusedTables")]
    public partial class RetireUnusedTables : Migration
    {
        internal const string DropSql = """
            DROP TABLE IF EXISTS [AccessibilityReportEvents];
            DROP TABLE IF EXISTS [InterviewMeetings];
            DROP TABLE IF EXISTS [OrganizationRegistrationDecisions];
            DROP TABLE IF EXISTS [QueueEvents];
            DROP TABLE IF EXISTS [ServiceAvailability];
            DROP TABLE IF EXISTS [SubscriptionUsage];
            DROP TABLE IF EXISTS [UserCareerSkills];
            DROP TABLE IF EXISTS [UserRecentPlaces];
            """;

        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(DropSql);

        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new System.NotSupportedException("Retired unused tables cannot be recreated by a migration; restore the pre-migration backup.");
    }
}
