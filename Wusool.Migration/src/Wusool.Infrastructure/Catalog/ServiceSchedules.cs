using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Infrastructure.Catalog;
internal static class ServiceSchedules
{
 internal static async Task<Dictionary<Guid,OperatingSchedule>> Load(WusoolDbContext db,Guid branch,IEnumerable<Guid> ids,CancellationToken ct)
 {
  var keys=ids.Distinct().ToArray();if(keys.Length==0)return [];
  return await db.Set<OperatingSchedule>().AsNoTracking().Where(p=>p.BranchId==branch&&keys.Contains(p.Id)).Include(p=>p.Week).ThenInclude(d=>d.Periods).Include(p=>p.SpecialDays).ThenInclude(d=>d.Periods).Include(p=>p.Closures).AsSplitQuery().ToDictionaryAsync(p=>p.Id,ct);
 }
 internal static bool Allows(OperatingSchedule? plan,DateOnly date,int start,int duration)
 {
  if(plan==null)return true;if(plan.Closures.Any(c=>c.Date==date))return false;
  var special=plan.SpecialDays.SingleOrDefault(s=>s.Date==date);if(special!=null)return !special.IsClosed&&special.Periods.Any(p=>start>=p.OpenMinute&&start+duration<=p.CloseMinute);
  return plan.Week.Count==0||Bookings.Allows(plan,date,start,duration);
 }
}
