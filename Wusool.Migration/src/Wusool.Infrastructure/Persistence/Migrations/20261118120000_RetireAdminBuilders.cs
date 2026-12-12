using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Retires the admin builder/automation pages (feature flags, rules, automations, scheduled reports,
    /// message templates, content/navigation editors, form builder, workflow builder, requirements builder,
    /// AI provider settings/templates). Every dropped table was empty when this migration was written.
    /// Kept tables lose only their foreign keys (and the FK indexes) to the dropped tables; their columns stay (all values were NULL).
    /// Down cannot recreate dropped data: restore the pre-migration database backup instead
    /// (Wusool_Dev-20261118-before-admin-removal.bak).
    /// </summary>
    [DbContext(typeof(WusoolDbContext))]
    [Migration("20261118120000_RetireAdminBuilders")]
    public partial class RetireAdminBuilders : Migration
    {
        internal const string DropSql = """
            IF OBJECT_ID(N'FK_DeliveryOutbox_MessageTemplates_TemplateId', N'F') IS NOT NULL
                ALTER TABLE [DeliveryOutbox] DROP CONSTRAINT [FK_DeliveryOutbox_MessageTemplates_TemplateId];
            IF OBJECT_ID(N'FK_AiAnalysisJobs_AiProviderConfigurations_ProviderConfigurationId', N'F') IS NOT NULL
                ALTER TABLE [AiAnalysisJobs] DROP CONSTRAINT [FK_AiAnalysisJobs_AiProviderConfigurations_ProviderConfigurationId];
            DROP INDEX IF EXISTS [IX_DeliveryOutbox_TemplateId] ON [DeliveryOutbox];
            DROP INDEX IF EXISTS [IX_AiAnalysisJobs_ProviderConfigurationId] ON [AiAnalysisJobs];
            DROP TABLE IF EXISTS [AutomationRuns];
            DROP TABLE IF EXISTS [AutomationDefinitions];
            DROP TABLE IF EXISTS [BusinessRules];
            DROP TABLE IF EXISTS [ReportRuns];
            DROP TABLE IF EXISTS [ScheduledReports];
            DROP TABLE IF EXISTS [MessageTemplates];
            DROP TABLE IF EXISTS [FeatureFlags];
            DROP TABLE IF EXISTS [ContentEntries];
            DROP TABLE IF EXISTS [NavigationMenuItems];
            DROP TABLE IF EXISTS [DynamicFormOptions];
            DROP TABLE IF EXISTS [DynamicFormFields];
            DROP TABLE IF EXISTS [DynamicFormDefinitions];
            DROP TABLE IF EXISTS [DomainFormAnswers];
            DROP TABLE IF EXISTS [WorkflowStages];
            DROP TABLE IF EXISTS [WorkflowDefinitions];
            DROP TABLE IF EXISTS [RequirementDefinitions];
            DROP TABLE IF EXISTS [AiPromptTemplates];
            DROP TABLE IF EXISTS [AiProviderConfigurations];
            """;

        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(DropSql);

        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new System.NotSupportedException("Retired admin builder tables cannot be recreated by a migration; restore the pre-migration backup.");
    }
}
