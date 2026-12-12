using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace Wusool.Infrastructure.Persistence.Migrations;
public partial class Consolidation136ExpandAndReconcile : Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
  foreach(var stage in new[]{"10-expand.sql","20-backfill.sql","30-compatibility.sql","40-reconcile.sql"})
   migrationBuilder.Sql(Consolidation136Sql.Read(stage));
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new System.InvalidOperationException("Automatic destructive rollback is forbidden. Retain additive objects and follow the approved recovery plan.");
}
