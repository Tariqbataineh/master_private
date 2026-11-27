using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Billing;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 [HttpGet("/api/admin/billing/invoices")]
 public Task<IActionResult> Invoices([FromQuery]int page=1,CancellationToken ct=default)=>Run(async()=>{
  Page(page);var q=db.Set<Invoice>().AsNoTracking();return new{page,total=await q.CountAsync(ct),items=await q.OrderByDescending(i=>i.CreatedAt).ThenBy(i=>i.Id).Skip((page-1)*100).Take(100).Select(i=>new{i.Id,i.OrganizationId,organizationName=db.Set<Wusool.Domain.Catalog.Organization>().Where(o=>o.Id==i.OrganizationId).Select(o=>o.Name).FirstOrDefault(),i.Number,i.Currency,i.Total,i.State,i.IssuedAt,i.DueAt,i.Version}).ToListAsync(ct)};
 },"page");
 [HttpGet("/api/admin/billing/invoices/{id:guid}/payments")]
 public Task<IActionResult> InvoicePayments(Guid id,[FromQuery]int page=1,CancellationToken ct=default)=>Run(async()=>{
  Page(page);if(!await db.Set<Invoice>().AnyAsync(i=>i.Id==id,ct))throw Missing();var q=db.Set<PaymentTransaction>().AsNoTracking().Where(p=>p.InvoiceId==id);return new{page,total=await q.CountAsync(ct),items=await q.OrderByDescending(p=>p.CreatedAt).ThenBy(p=>p.Id).Skip((page-1)*100).Take(100).Select(p=>new{p.Id,p.Provider,p.Currency,p.Amount,p.State,p.ConfirmedAt}).ToListAsync(ct)};
 },"page");
}

