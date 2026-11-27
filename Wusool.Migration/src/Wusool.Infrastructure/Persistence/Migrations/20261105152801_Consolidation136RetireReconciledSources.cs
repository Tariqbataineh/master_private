using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace Wusool.Infrastructure.Persistence.Migrations;
public partial class Consolidation136RetireReconciledSources : Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)=>migrationBuilder.Sql(Consolidation136Sql.Read("90-retire.REQUIRES-DESTRUCTIVE-APPROVAL.sql"));
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new System.InvalidOperationException("Automatic recreation of empty legacy tables would lose history. Explicit recovery approval and verified reverse data mapping required.");
}
