using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Billing;

namespace Wusool.Infrastructure.Catalog;
public sealed partial class OrganizationPortal
{
 public async Task<object> SubscriptionOverviewAsync(string owner,CancellationToken ct)
 {
  var c=await Context(owner,ct);var now=DateTimeOffset.UtcNow;
  // Explicit projections; no financial provider response is inferred from historical flags.
  var plans=await db.Set<SubscriptionPlan>().AsNoTracking().Where(p=>p.Enabled).OrderBy(p=>p.Code).Select(p=>new{p.Id,p.Code,p.Name,p.Description}).ToListAsync(ct);
  var ids=plans.Select(p=>p.Id).ToArray();
  var prices=await db.Set<PlanPrice>().AsNoTracking().Where(p=>ids.Contains(p.PlanId)&&(p.ValidFrom==null||p.ValidFrom<=now)&&(p.ValidTo==null||p.ValidTo>now)).OrderBy(p=>p.PlanId).ThenBy(p=>p.BillingCycle).Select(p=>new{p.Id,p.PlanId,p.BillingCycle,p.Currency,p.Amount}).ToListAsync(ct);
  var entitlements=await db.Set<PlanEntitlement>().AsNoTracking().Where(p=>ids.Contains(p.PlanId)).OrderBy(p=>p.PlanId).ThenBy(p=>p.Code).Select(p=>new{p.PlanId,p.Code,p.Limit,p.Enabled}).ToListAsync(ct);
  var history=await db.Set<Wusool.Domain.Billing.Subscription>().AsNoTracking().Where(s=>s.OrganizationId==c.OrganizationId).OrderByDescending(s=>s.StartDate).Take(100).Select(s=>new{s.Id,s.PlanId,s.Origin,s.Status,s.StartDate,s.EndDate,s.NonExpiring}).ToListAsync(ct);
  var invoices=await db.Set<Invoice>().AsNoTracking().Where(i=>i.OrganizationId==c.OrganizationId).OrderByDescending(i=>i.CreatedAt).Take(100).Select(i=>new{i.Id,i.Number,i.SubscriptionId,i.Currency,i.Total,i.State,i.IssuedAt,i.DueAt}).ToListAsync(ct);
  return new{current=await subscriptions.CurrentAsync(c.OrganizationId,ct),branchUsage=c.AllBranches?(int?)await Branches(c).CountAsync(ct):null,history,invoices,plans,prices,entitlements,paymentAvailable=false,paymentReason="Authoritative payment provider is not configured; no checkout, renewal, settlement or entitlement activation was performed."};
 }
 public async Task<object> ScheduleEmploymentAsync(string owner,Guid application,Guid expected,EmploymentScheduleInput input,CancellationToken ct)
 {
  var c=await RecruitContext(owner,ct);if(input.StartAt<=DateTimeOffset.UtcNow||input.Instructions.Length>10000)throw Invalid("Choose a future employment start and valid workplace instructions.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var app=await ScopedApplications(c).SingleOrDefaultAsync(a=>a.Id==application,ct)??throw Missing();
  if(app.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Application changed.");
  if(app.Decision!="accepted"||app.EmploymentStatus=="start-confirmed")throw new ResourceFailure(409,"INVALID_STATE","Only accepted candidates awaiting employment start may be scheduled.");
  var branch=await Branches(c).Where(b=>b.Id==input.BranchId&&b.Active).Select(b=>new{b.Id,b.Name,b.Address}).SingleOrDefaultAsync(ct)??throw Missing();
  app.EmploymentStartAt=input.StartAt;app.EmploymentStatus="awaiting-start";app.CandidateMessage=input.Instructions.Trim();
  db.RecruitmentApplicationEvents.Add(new(){ApplicationId=application,ActorId=owner,Action="Employment start scheduled",CandidateMessage=app.CandidateMessage,PrivateDetail=JsonSerializer.Serialize(new{branch.Id,branch.Name,branch.Address,input.StartAt})});
  Event(owner,app,"Employment start scheduled");await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
  return new{app.Id,revision=app.Version,app.EmploymentStartAt,app.EmploymentStatus};
 }
}

