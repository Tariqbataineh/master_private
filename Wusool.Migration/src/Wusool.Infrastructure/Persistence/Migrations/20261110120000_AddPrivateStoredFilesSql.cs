using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wusool.Infrastructure.Persistence.Migrations;

[DbContext(typeof(WusoolDbContext))]
[Migration("20261110120000_AddPrivateStoredFilesSql")]
public sealed class AddPrivateStoredFilesSql : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PrivateStoredFiles",
            columns: table => new
            {
                StorageKey = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                Content = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                Sha256 = table.Column<byte[]>(type: "binary(32)", nullable: false),
                Size = table.Column<long>(type: "bigint", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                IsConfirmed = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_PrivateStoredFiles", x => x.StorageKey));

        migrationBuilder.CreateIndex(
            name: "IX_PrivateStoredFiles_IsConfirmed",
            table: "PrivateStoredFiles",
            column: "IsConfirmed");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Explicitly forbid accidental removal of private documents.
        throw new InvalidOperationException("PrivateStoredFiles contains document bytes; rollback requires an approved backup and data-migration plan.");
    }
}
