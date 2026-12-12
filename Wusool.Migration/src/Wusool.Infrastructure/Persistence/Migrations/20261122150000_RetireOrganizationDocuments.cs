using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The admin Documents feature (pages and server routes) was removed; its only table, OrganizationDocuments, was
    /// empty and no kept table references it. Down cannot recreate it: restore
    /// C:\Users\Public\Wusool_Dev-20261122-before-documents-retire.bak instead.
    /// </summary>
    [DbContext(typeof(WusoolDbContext))]
    [Migration("20261122150000_RetireOrganizationDocuments")]
    public partial class RetireOrganizationDocuments : Migration
    {
        internal const string DropSql = """
            IF EXISTS (SELECT 1 FROM [OrganizationDocuments]) THROW 51010, 'OrganizationDocuments is not empty; nothing was dropped.', 1;
            DROP TABLE [OrganizationDocuments];
            """;

        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(DropSql);

        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new System.NotSupportedException("The retired table cannot be recreated by a migration; restore the pre-migration backup.");
    }
}
