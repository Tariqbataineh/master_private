using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Administration;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Infrastructure.Administration;
public static class WorkflowContracts
{
 public static readonly IReadOnlyDictionary<string,string[]> States=new Dictionary<string,string[]>{{"support",["Open","In Progress","Resolved","Closed"]},{"branch-review",["draft","rejected","pending-review","approved"]}};
 public static bool NativeEdge(string target,string from,string to)=>target=="support"?States[target].Contains(from)&&States[target].Contains(to)&&from!=to:target=="branch-review"&&(from is "draft" or "rejected")&&to=="pending-review"||target=="branch-review"&&from=="pending-review"&&(to is "approved" or "rejected");
 // Custom published workflows were retired with the Workflow Builder; the built-in states and edges apply.
 public static Task Assert(WusoolDbContext db,string target,string from,string to,CancellationToken ct)=>Task.CompletedTask;
}
