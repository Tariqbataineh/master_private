using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Translatable address and city for localized catalog records (branches and organizations).
    /// Two nullable columns on the canonical LocalizedTexts table; the v136_* compatibility views,
    /// triggers and procedures list their columns explicitly and are unaffected. Base tables keep
    /// the original (Arabic) address/city; a translation row only adds the other language.
    /// </summary>
    [DbContext(typeof(WusoolDbContext))]
    [Migration("20261121120000_LocalizedTextAddressCity")]
    public partial class LocalizedTextAddressCity : Migration
    {
        internal const string UpSql = """
            IF COL_LENGTH('dbo.LocalizedTexts', 'Address') IS NULL
                ALTER TABLE dbo.[LocalizedTexts] ADD [Address] nvarchar(1000) NULL;
            IF COL_LENGTH('dbo.LocalizedTexts', 'City') IS NULL
                ALTER TABLE dbo.[LocalizedTexts] ADD [City] nvarchar(200) NULL;
            """;

        internal const string DownSql = """
            IF COL_LENGTH('dbo.LocalizedTexts', 'City') IS NOT NULL
                ALTER TABLE dbo.[LocalizedTexts] DROP COLUMN [City];
            IF COL_LENGTH('dbo.LocalizedTexts', 'Address') IS NOT NULL
                ALTER TABLE dbo.[LocalizedTexts] DROP COLUMN [Address];
            """;

        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(UpSql);

        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(DownSql);
    }
}
