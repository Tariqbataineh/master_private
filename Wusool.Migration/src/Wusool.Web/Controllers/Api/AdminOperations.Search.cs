using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Billing;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 [HttpGet("/api/admin/search")]public Task<IActionResult> Search([FromQuery]string q="",CancellationToken ct=default)=>Run(async()=>{q=q.Trim();if(q.Length is <1 or >200)throw Invalid("Enter a search term (maximum 200 characters).");
 var organizations=db.Set<Organization>().AsNoTracking().Where(o=>!o.IsDeleted&&(o.Name.Contains(q)||(o.ContactEmail??"").Contains(q)));
 var branches=db.Set<Branch>().AsNoTracking().Where(b=>!b.IsDeleted&&(b.Name.Contains(q)||(b.City??"").Contains(q)||(b.Address??"").Contains(q)));
 var users=db.Users.AsNoTracking().Where(u=>(u.Email??"").Contains(q));var tickets=db.Set<SupportRequest>().AsNoTracking().Where(t=>t.Subject.Contains(q)||t.Description.Contains(q));var reviews=db.VisitReviews.AsNoTracking().Where(r=>!r.IsDeleted&&((r.Title??"").Contains(q)||r.Comment.Contains(q)));var subscriptions=db.Set<Subscription>().AsNoTracking().Where(s=>s.Origin.Contains(q)||s.Status.Contains(q)||db.Set<Organization>().Any(o=>o.Id==s.OrganizationId&&o.Name.Contains(q)));
 return new{organizations=new{total=await organizations.CountAsync(ct),items=await organizations.OrderBy(o=>o.Name).ThenBy(o=>o.Id).Take(8).Select(o=>new{o.Id,name=o.Name}).ToListAsync(ct)},branches=new{total=await branches.CountAsync(ct),items=await branches.OrderBy(b=>b.Name).ThenBy(b=>b.Id).Take(8).Select(b=>new{b.Id,name=b.Name}).ToListAsync(ct)},users=new{total=await users.CountAsync(ct),items=await users.OrderBy(u=>u.Id).Take(8).Select(u=>new{u.Id,name=u.Email}).ToListAsync(ct)},tickets=new{total=await tickets.CountAsync(ct),items=await tickets.OrderByDescending(t=>t.CreatedAt).ThenBy(t=>t.Id).Take(8).Select(t=>new{t.Id,t.Subject}).ToListAsync(ct)},reviews=new{total=await reviews.CountAsync(ct),items=await reviews.OrderByDescending(r=>r.CreatedAt).ThenBy(r=>r.Id).Take(8).Select(r=>new{r.Id,title=r.Title}).ToListAsync(ct)},subscriptions=new{total=await subscriptions.CountAsync(ct),items=await subscriptions.OrderBy(s=>s.Id).Take(8).Select(s=>new{s.Id,plan=s.Origin}).ToListAsync(ct)}};
 },"q");
}
