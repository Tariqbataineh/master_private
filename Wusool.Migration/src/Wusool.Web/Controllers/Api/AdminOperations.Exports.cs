using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Billing;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 async Task<object> ExportPage<T>(IQueryable<T> query,int page,CancellationToken ct)=>new{page,total=await query.CountAsync(ct),items=await query.Skip((page-1)*100).Take(100).ToListAsync(ct)};
 [HttpGet("/api/admin/exports/{entity}")]
 public Task<IActionResult> Export(string entity,[FromQuery]int page=1,CancellationToken ct=default)=>Run(async()=>{Page(page);return entity switch{
  "organizations"=>await ExportPage(db.Set<Organization>().AsNoTracking().Where(o=>!o.IsDeleted).OrderBy(o=>o.Id).Select(o=>new{o.Id,o.Name,o.Type,o.City,o.Status,o.ApprovalStatus}),page,ct),
  "branches"=>await ExportPage(db.Set<Branch>().AsNoTracking().Where(b=>!b.IsDeleted).OrderBy(b=>b.Id).Select(b=>new{b.Id,b.OrganizationId,b.Name,b.City,b.Status,b.IsPublished,b.Latitude,b.Longitude}),page,ct),
  "users"=>await ExportPage(db.Users.AsNoTracking().OrderBy(u=>u.Id).Select(u=>new{u.Id,u.Email,u.EmailConfirmed}),page,ct),
  "tickets"=>await ExportPage(db.Set<SupportRequest>().AsNoTracking().OrderBy(s=>s.Id).Select(s=>new{s.Id,s.RequesterId,s.OrganizationId,s.BranchId,s.Subject,s.Status,s.Priority,s.AssignedToUserId,s.CreatedAt}),page,ct),
  "reviews"=>await ExportPage(db.VisitReviews.AsNoTracking().Where(r=>!r.IsDeleted).OrderBy(r=>r.Id).Select(r=>new{r.Id,r.UserId,r.BranchId,r.Rating,r.Title,r.Comment,r.State,r.CreatedAt}),page,ct),
  "subscriptions"=>await ExportPage(db.Set<Subscription>().AsNoTracking().OrderBy(s=>s.Id).Select(s=>new{s.Id,s.OrganizationId,s.Origin,s.Status,s.StartDate,s.EndDate,s.NonExpiring}),page,ct),
  _=>throw Invalid("Only explicitly reviewed operational export DTOs are supported; private source snapshots and raw backup are excluded.")};},"page");
}
