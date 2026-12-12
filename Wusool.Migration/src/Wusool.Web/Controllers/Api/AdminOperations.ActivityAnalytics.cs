using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Security;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 [HttpGet("/api/admin/analytics/activity")]
 public Task<IActionResult> ActivityAnalytics([FromQuery]int days=30,CancellationToken ct=default)=>Run(async()=>{if(days is not(7 or 30 or 365))throw Invalid("Supported period required.");var until=DateTimeOffset.UtcNow;var since=until.AddDays(-days);var q=db.Set<AuditEvent>().AsNoTracking().Where(a=>a.OccurredAt>=since&&a.OccurredAt<=until);var actions=await q.GroupBy(a=>a.Action).Select(g=>new{action=g.Key,count=g.Count()}).OrderByDescending(g=>g.count).ThenBy(g=>g.action).ToListAsync(ct);var security=await db.Set<SecurityEvent>().AsNoTracking().Where(e=>e.OccurredAt>=since&&e.OccurredAt<=until).GroupBy(e=>e.Event).Select(g=>new{kind=g.Key,count=g.Count()}).ToListAsync(ct);return new{since,until,days,auditEvents=await q.CountAsync(ct),actions,securityEvents=security,activities=await q.OrderByDescending(a=>a.OccurredAt).ThenBy(a=>a.Id).Take(100).Select(a=>new{a.Id,a.Action,a.ResourceType,a.ResourceId,a.OccurredAt}).ToListAsync(ct),scope="Recorded events in this period, not reconstructed historical entity counts."};},"days");
}
