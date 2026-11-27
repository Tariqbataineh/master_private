using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Database reduction (2026-11-22):
    ///  * Catalog import provenance (CatalogImportBatches, CatalogSources, CatalogSourceSnapshots,
    ///    UnresolvedCatalogBranches, HistoricalServiceActors) — never read by the running app; ~38 MB.
    ///    Their rows were exported to wusool-backups/import-provenance-20261122/*.json first.
    ///  * Identity tables for features that are not used: AspNetRoleClaims (role claims) and
    ///    AspNetUserLogins (external logins). AspNetUserClaims and AspNetUserTokens stay.
    /// No kept table has a foreign key to any of these. Down cannot recreate them: restore
    /// Wusool_Dev-20261122-before-import-identity-retire.bak instead.
    /// </summary>
    [DbContext(typeof(WusoolDbContext))]
    [Migration("20261122090000_RetireImportProvenanceAndUnusedIdentity")]
    public partial class RetireImportProvenanceAndUnusedIdentity : Migration
    {
        internal const string DropSql = """
            DROP TABLE IF EXISTS [HistoricalServiceActors];
            DROP TABLE IF EXISTS [UnresolvedCatalogBranches];
            DROP TABLE IF EXISTS [CatalogSourceSnapshots];
            DROP TABLE IF EXISTS [CatalogSources];
            DROP TABLE IF EXISTS [CatalogImportBatches];
            DROP TABLE IF EXISTS [AspNetRoleClaims];
            DROP TABLE IF EXISTS [AspNetUserLogins];
            """;

        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(DropSql);

        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new System.NotSupportedException("Retired tables cannot be recreated by a migration; restore the pre-migration backup.");
    }
}
