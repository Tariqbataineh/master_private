namespace Wusool.Infrastructure.Persistence;
public static class Consolidation136Sql
{
 public static string Read(string stage)
 {
  if(stage is not ("10-expand.sql" or "20-backfill.sql" or "30-compatibility.sql" or "40-reconcile.sql" or "50-cutover.REQUIRES-APPROVAL.sql" or "90-retire.REQUIRES-DESTRUCTIVE-APPROVAL.sql"))throw new ArgumentOutOfRangeException(nameof(stage));
  using var stream=typeof(Consolidation136Sql).Assembly.GetManifestResourceStream("Wusool.Infrastructure.Persistence.Consolidation136."+stage)??throw new InvalidOperationException("Deployment SQL resource missing.");
  using var reader=new StreamReader(stream);return reader.ReadToEnd();
 }
}
