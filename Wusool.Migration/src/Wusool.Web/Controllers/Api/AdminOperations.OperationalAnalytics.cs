using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Bookings;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Billing;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 public sealed class RecordedDay {public int Day {get;set;}public long Count {get;set;}}
 async Task<List<RecordedDay>> RecordedDays(bool security,DateTimeOffset since,DateTimeOffset until,CancellationToken ct)
 {
  // Fixed table names; all dates are parameters. Aggregate in SQL, never load event bodies.
  if(db.Database.IsSqlServer())return security
   ?await db.Database.SqlQuery<RecordedDay>($"SELECT [Day],COUNT_BIG(*) AS [Count] FROM (SELECT DATEDIFF(day,{since},SWITCHOFFSET([OccurredAt],'+00:00')) AS [Day] FROM dbo.SecurityEvents WHERE [OccurredAt]>={since} AND [OccurredAt]<={until}) AS [events] GROUP BY [Day]").ToListAsync(ct)
   :await db.Database.SqlQuery<RecordedDay>($"SELECT [Day],COUNT_BIG(*) AS [Count] FROM (SELECT DATEDIFF(day,{since},SWITCHOFFSET([OccurredAt],'+00:00')) AS [Day] FROM dbo.AuditEvents WHERE [OccurredAt]>={since} AND [OccurredAt]<={until}) AS [events] GROUP BY [Day]").ToListAsync(ct);
  // Existing relational test fixture stores DateTimeOffset as UTC ticks.
  return security
   ?await db.Database.SqlQuery<RecordedDay>($"SELECT CAST(([OccurredAt]-{since.UtcTicks})/{TimeSpan.TicksPerDay} AS INTEGER) AS [Day],COUNT(*) AS [Count] FROM SecurityEvents WHERE [OccurredAt]>={since.UtcTicks} AND [OccurredAt]<={until.UtcTicks} GROUP BY [Day]").ToListAsync(ct)
   :await db.Database.SqlQuery<RecordedDay>($"SELECT CAST(([OccurredAt]-{since.UtcTicks})/{TimeSpan.TicksPerDay} AS INTEGER) AS [Day],COUNT(*) AS [Count] FROM AuditEvents WHERE [OccurredAt]>={since.UtcTicks} AND [OccurredAt]<={until.UtcTicks} GROUP BY [Day]").ToListAsync(ct);
 }
 [HttpGet("/api/admin/analytics/operations")]
 public Task<IActionResult> OperationalAnalytics([FromQuery]int days=30,CancellationToken ct=default)=>Run(async()=>{
  if(days is not(7 or 30 or 365))throw Invalid("Choose 7, 30 or 365 UTC calendar days.");var until=DateTimeOffset.UtcNow;var since=new DateTimeOffset(until.UtcDateTime.Date,TimeSpan.Zero).AddDays(1-days);
  var audit=(await RecordedDays(false,since,until,ct)).ToDictionary(x=>x.Day,x=>x.Count);var security=(await RecordedDays(true,since,until,ct)).ToDictionary(x=>x.Day,x=>x.Count);
  var organizations=await db.Set<Organization>().AsNoTracking().Where(o=>!o.IsDeleted).GroupBy(o=>new{o.Status,o.ApprovalStatus}).Select(g=>new{g.Key.Status,g.Key.ApprovalStatus,count=g.Count()}).ToListAsync(ct);
  var branches=await db.Set<Branch>().AsNoTracking().Where(b=>!b.IsDeleted&&!b.Organization.IsDeleted).GroupBy(b=>new{b.Status,b.IsPublished}).Select(g=>new{g.Key.Status,g.Key.IsPublished,count=g.Count()}).ToListAsync(ct);
  var support=await db.Set<SupportRequest>().AsNoTracking().GroupBy(s=>s.Status).Select(g=>new{status=g.Key,count=g.Count()}).OrderBy(x=>x.status).ToListAsync(ct);
  var bookings=await db.Set<Booking>().AsNoTracking().Where(b=>!b.IsDeleted).GroupBy(b=>new{b.Status,b.JourneyState}).Select(g=>new{g.Key.Status,g.Key.JourneyState,count=g.Count()}).ToListAsync(ct);
  var reviews=await db.VisitReviews.AsNoTracking().Where(r=>!r.IsDeleted).GroupBy(r=>r.State).Select(g=>new{state=g.Key,count=g.Count()}).OrderBy(x=>x.state).ToListAsync(ct);
  var subscriptions=await db.Set<Subscription>().AsNoTracking().GroupBy(s=>new{s.Origin,s.Status}).Select(g=>new{g.Key.Origin,g.Key.Status,count=g.Count()}).ToListAsync(ct);
  return new{since,until,days,timeZone="UTC",users=await db.Users.CountAsync(ct),organizations,branches,support,bookings,reviews,subscriptions,
   daily=Enumerable.Range(0,days).Select(i=>new{date=since.AddDays(i).ToString("yyyy-MM-dd"),auditEvents=audit.GetValueOrDefault(i),securityEvents=security.GetValueOrDefault(i)}).ToArray(),
   scope="Current SQL distributions are snapshots. Daily counts describe recorded events only; no historical population, revenue or missing telemetry is reconstructed."};
 },"days");
}
