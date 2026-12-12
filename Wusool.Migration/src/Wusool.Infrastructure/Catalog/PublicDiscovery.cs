using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Infrastructure.Catalog;
public sealed class PublicDiscovery(WusoolDbContext db):IPublicDiscovery
{
 static void Page(int page){if(page is <1 or >100000)throw new ResourceFailure(400,"VALIDATION_ERROR","Invalid page.");}
 public async Task<CatalogPage<VisitorPlace>> PlacesAsync(string? search,int page,CancellationToken ct,Guid? id=null)
 {
  Page(page);if(search?.Length>200)throw new ResourceFailure(400,"VALIDATION_ERROR","Search is too long.");var q=CatalogReader.Published(db);if(id.HasValue)q=q.Where(b=>b.Id==id.Value);if(!string.IsNullOrWhiteSpace(search))q=q.Where(b=>b.Name.Contains(search)||b.Organization.Name.Contains(search)||db.Set<TicketService>().Any(s=>s.BranchId==b.Id&&!s.IsRemoved&&s.Active&&s.IsPublished&&s.Status=="published"&&s.Name.Contains(search)));
  var now=DateTimeOffset.UtcNow;
  var rows=await q.OrderBy(b=>b.Name).ThenBy(b=>b.Id).Skip((page-1)*100).Take(100).Select(b=>new{b.Id,b.OrganizationId,b.Name,OrganizationName=b.Organization.Name,b.City,b.Address,b.Organization.Type,b.Latitude,b.Longitude,b.Description,Score=db.Set<Wusool.Domain.Schema.Catalog.BranchAccessibilityAssessment>().Where(a=>a.BranchId==b.Id&&!a.IsDemo&&a.Source=="manual-percent"&&a.VerifiedAt!=null&&a.VerifiedAt<=now&&a.VerifiedById!=null&&db.Users.Any(u=>u.Id==a.VerifiedById)&&a.Score>=0&&a.Score<=100).OrderByDescending(a=>a.VerifiedAt).ThenByDescending(a=>a.Id).Select(a=>a.Score).FirstOrDefault()}).ToListAsync(ct);
  var ids=rows.Select(b=>b.Id).ToArray();
  var count=page==1&&rows.Count<100?rows.Count:await q.CountAsync(ct);
  // An exhausted/empty page has no children. Preserve total/page metadata without
  // opening two more SQL connections for facilities and services that cannot exist.
  if (ids.Length == 0) return new(Array.Empty<VisitorPlace>(), count, page, 100);
  var features=await db.BranchFacilities.AsNoTracking().Where(f=>ids.Contains(f.BranchId)).Select(f=>new{f.BranchId,Code=db.AccessibilityFeatures.Where(a=>a.Id==f.FeatureId).Select(a=>a.Code).Single(),Available=f.VerifiedAt!=null&&f.VerifiedAt<=now&&f.VerifiedById!=null&&db.Users.Any(u=>u.Id==f.VerifiedById)?f.Available:null}).ToListAsync(ct);
  var services=await db.Set<TicketService>().AsNoTracking().Where(s=>ids.Contains(s.BranchId)&&!s.IsRemoved&&s.Active&&s.IsPublished&&s.Status=="published"&&CatalogReader.Published(db).Any(b=>b.Id==s.BranchId&&b.OrganizationId==s.OrganizationId)).OrderBy(s=>s.Name).Select(s=>new{s.BranchId,Data=new PublicService(s.Id,s.Name,s.Description,s.Category)}).ToListAsync(ct);
  var ff=features.ToLookup(f=>f.BranchId);var ss=services.ToLookup(s=>s.BranchId);return new(rows.Select(b=>new VisitorPlace(b.Id,b.OrganizationId,b.OrganizationName+" — "+b.Name,b.Name,b.OrganizationName,b.City,b.Address,b.Type,b.Latitude,b.Longitude,b.Description,b.Score,ff[b.Id].Select(f=>new PublicFacility(f.Code,f.Available)).ToArray(),ss[b.Id].Select(s=>s.Data).ToArray())).ToArray(),count,page,100);
 }
 public async Task<CatalogPage<VisitorReview>> ReviewsAsync(Guid? branch,int page,CancellationToken ct)
 {
  Page(page);var published=CatalogReader.Published(db);var q=db.VisitReviews.AsNoTracking().Where(r=>!r.IsDeleted&&r.State=="Visible"&&published.Any(b=>b.Id==r.BranchId));if(branch!=null)q=q.Where(r=>r.BranchId==branch);
  var count=await q.CountAsync(ct);var rows=await q.OrderByDescending(r=>r.CreatedAt).ThenBy(r=>r.Id).Skip((page-1)*100).Take(100).Select(r=>new VisitorReview(r.Id,r.BranchId,published.Where(b=>b.Id==r.BranchId).Select(b=>b.Name).Single(),published.Where(b=>b.Id==r.BranchId).Select(b=>b.City).Single(),published.Where(b=>b.Id==r.BranchId).Select(b=>b.Organization.Type).Single(),r.Rating,r.Title,r.Comment,r.CreatedAt,db.Set<Wusool.Domain.Bookings.Booking>().Any(b=>b.Id==r.BookingId&&b.UserId==r.UserId&&b.BranchId==r.BranchId&&!b.IsDeleted&&b.Status=="completed"))).ToListAsync(ct);return new(rows,count,page,100);
 }
 public async Task<object> HoursAsync(Guid id,CancellationToken ct){var branch=await CatalogReader.Published(db).Where(b=>b.Id==id).Select(b=>new{b.OperatingScheduleId}).SingleOrDefaultAsync(ct)??throw new ResourceFailure(404,"NOT_FOUND","Published branch not found.");if(branch.OperatingScheduleId==null)return new{configured=false};return await db.Set<OperatingSchedule>().AsNoTracking().Where(s=>s.Id==branch.OperatingScheduleId&&s.BranchId==id).Select(s=>new{configured=true,week=s.Week.OrderBy(d=>d.Day).Select(d=>new{d.Day,d.IsOpen,periods=d.Periods.Select(p=>new{p.OpenMinute,p.CloseMinute}).ToList()}).ToList(),closedDates=s.Closures.Select(c=>c.Date).ToList(),specialDays=s.SpecialDays.Select(d=>new{d.Date,d.IsClosed,periods=d.Periods.Select(p=>new{p.OpenMinute,p.CloseMinute}).ToList()}).ToList()}).SingleOrDefaultAsync(ct)??throw new ResourceFailure(503,"HOURS_UNAVAILABLE","Approved hours require review.");}
 public async Task<object> JobsAsync(int page,CancellationToken ct){Page(page);var today=DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow,"Asia/Amman").DateTime);var q=db.JobVacancies.AsNoTracking().Where(v=>v.State=="published"&&v.ClosingDate>=today&&db.Set<Organization>().Any(o=>o.Id==v.OrganizationId&&!o.IsDeleted&&o.Status=="active"&&o.ApprovalStatus=="approved"));return new{total=await q.CountAsync(ct),page,items=await q.OrderBy(v=>v.Title).ThenBy(v=>v.Id).Skip((page-1)*100).Take(100).Select(v=>new{v.Id,v.Title,v.Description,v.Qualifications,v.Positions,v.ClosingDate}).ToListAsync(ct)};}
}
