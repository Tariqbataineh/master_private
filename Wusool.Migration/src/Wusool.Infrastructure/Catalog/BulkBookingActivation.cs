using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Billing;
using Wusool.Domain.Bookings;
using Wusool.Domain.Communication;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public sealed record BulkBranchReadiness(Guid Id,string Name,string Organization,int Services,bool CreateHours,IReadOnlyList<string> Blockers);
public sealed record BulkBookingGrant(Guid OrganizationId,string Organization,int BranchLimit,int OrganizationUserLimit);
public sealed record BulkBookingPreview(string Scope,string Fingerprint,int Branches,int Services,bool CanApply,IReadOnlyList<BulkBranchReadiness> Items)
{
 public IReadOnlyList<BulkBookingGrant> Grants {get;init;}=[];
 public int ExcludedBranches {get;init;}
}

// No publication, entitlement grants, numerical defaults, translation rewrites or
// replace-all service edits. A blocked batch never writes even its ready subset.
public sealed class BulkBookingActivation(WusoolDbContext db,TimeProvider clock)
{
 public static HoursInput ConfirmedHours()=>BranchHours.Normalize(new(
  new[]{"sunday","monday","tuesday","wednesday","thursday","friday","saturday"}.ToDictionary(d=>d,d=>
   d is "friday" or "saturday"?new HoursDay(false,"","",[]):new HoursDay(true,"09:00","17:00",[new("09:00","17:00")])),[],[]));
 private sealed record Loaded(List<Branch> Branches,List<TicketService> Services,List<OperatingSchedule> Plans,BulkBookingPreview Preview);
 private async Task<Loaded> Load(string scope,bool tracking,bool approvedGrant,CancellationToken ct)
 {
  if(scope is not("all" or "published" or "published-services"))throw new ResourceFailure(400,"VALIDATION_ERROR","Choose all, published or published-services branches.");
  var query=db.Set<Branch>().Where(b=>!b.IsDeleted&&!b.Organization.IsDeleted);
  var allCount=await query.CountAsync(ct);
  // Materialize this bounded ID set. Embedding Published(db)'s AsNoTracking
  // subquery in the tracked mutation query propagates its query metadata and
  // can silently detach the outer Branch entities while inserts still persist.
  if(scope is "published" or "published-services"){var published=await CatalogReader.Published(db).Select(b=>b.Id).ToArrayAsync(ct);query=query.Where(b=>published.Contains(b.Id));}
  if(scope=="published-services")query=query.Where(b=>db.Set<TicketService>().Any(s=>s.BranchId==b.Id&&!s.IsRemoved&&s.Active&&s.Available&&s.IsPublished&&s.Status=="published"));
  var branches=await (tracking?query.AsTracking():query.AsNoTracking()).Include(b=>b.Organization).OrderBy(b=>b.Id).Take(2001).ToListAsync(ct);
  if(branches.Count>2000)throw new ResourceFailure(400,"BATCH_TOO_LARGE","At most 2000 branches may be processed.");
  var ids=branches.Select(b=>b.Id).ToArray();
  var services=await (tracking?db.Set<TicketService>().AsTracking():db.Set<TicketService>().AsNoTracking()).Where(s=>ids.Contains(s.BranchId)&&!s.IsRemoved).OrderBy(s=>s.Id).ToListAsync(ct);
  var orgIds=branches.Select(b=>b.OrganizationId).Distinct().ToArray();
  var subscriptions=await db.Set<Subscription>().AsNoTracking().Include(s=>s.Entitlements).Where(s=>orgIds.Contains(s.OrganizationId)).OrderBy(s=>s.Id).ToListAsync(ct);
  var branchCounts=await db.Set<Branch>().Where(b=>orgIds.Contains(b.OrganizationId)&&!b.IsDeleted).GroupBy(b=>b.OrganizationId).Select(g=>new{Id=g.Key,Count=g.Count()}).ToDictionaryAsync(x=>x.Id,x=>x.Count,ct);
  var memberCounts=await db.Set<OrganizationMembership>().Where(m=>orgIds.Contains(m.OrganizationId)&&m.Active).GroupBy(m=>m.OrganizationId).Select(g=>new{Id=g.Key,Count=g.Count()}).ToDictionaryAsync(x=>x.Id,x=>x.Count,ct);
  var plans=await db.Set<OperatingSchedule>().AsNoTracking().Where(p=>ids.Contains(p.BranchId)).Include(p=>p.Week).ThenInclude(d=>d.Periods).Include(p=>p.SpecialDays).ThenInclude(d=>d.Periods).Include(p=>p.Closures).AsSplitQuery().ToListAsync(ct);
  var pending=await db.Set<HoursChangeRequest>().AsNoTracking().Where(h=>ids.Contains(h.BranchId)&&h.Status=="pending").OrderBy(h=>h.Id).Select(h=>new{h.BranchId,h.Version}).ToListAsync(ct);
  var future=await db.Set<Booking>().AsNoTracking().Where(b=>ids.Contains(b.BranchId)&&!b.IsDeleted&&b.StartsAt>clock.GetUtcNow()&&(b.Status=="pending"||b.Status=="confirmed"||b.Status=="in-progress")).Select(b=>b.BranchId).Distinct().ToListAsync(ct);
  var now=clock.GetUtcNow();var byBranch=services.ToLookup(s=>s.BranchId);var byOrganization=subscriptions.ToLookup(s=>s.OrganizationId);var byPlan=plans.ToDictionary(p=>p.Id);var pendingBranches=pending.Select(p=>p.BranchId).ToHashSet();var booked=future.ToHashSet();
  var rows=new List<BulkBranchReadiness>();var grants=new Dictionary<Guid,BulkBookingGrant>();
  foreach(var b in branches)
  {
   var errors=new List<string>();var o=b.Organization;
   if(!b.Active||!b.IsPublished||b.Status is not("approved" or "published")||string.IsNullOrWhiteSpace(b.Name)||(string.IsNullOrWhiteSpace(b.City)&&string.IsNullOrWhiteSpace(b.Address))||o.Status!="active"||o.ApprovalStatus!="approved")errors.Add("PUBLICATION_REQUIRED");
   var current=byOrganization[b.OrganizationId].Where(s=>s.Status=="active"&&s.StartDate<=now&&(s.NonExpiring||s.EndDate>now)).OrderByDescending(s=>s.Origin=="admin-grant").ThenByDescending(s=>s.UpdatedAt).ThenBy(s=>s.Id).FirstOrDefault();
   if(current?.Entitlements?.BookingManagement!=true)
   {
    if(!approvedGrant)errors.Add("BOOKING_ENTITLEMENT_REQUIRED");
    // Never shadow, replace or prolong an existing paid/admin grant implicitly.
    else if(byOrganization[b.OrganizationId].Any())errors.Add("EXISTING_SUBSCRIPTION_REQUIRES_REVIEW");
    else grants.TryAdd(b.OrganizationId,new(b.OrganizationId,o.Name,branchCounts[b.OrganizationId],Math.Max(1,memberCounts.GetValueOrDefault(b.OrganizationId))));
   }
   var target=byBranch[b.Id].Where(IsTarget).ToArray();
   if(target.Length==0)errors.Add("NO_PUBLISHED_AVAILABLE_SERVICES");
   if(target.Any(s=>!ValidNumbers(s)))errors.Add("SERVICE_DURATION_CAPACITY_BUFFER_REQUIRED");
   if(target.Any(s=>s.OrganizationId!=b.OrganizationId))errors.Add("SERVICE_ORGANIZATION_MISMATCH");
   if(pendingBranches.Contains(b.Id))errors.Add("PENDING_HOURS_REVIEW");
   if(b.OperatingScheduleId is Guid schedule)
   {
    if(!byPlan.TryGetValue(schedule,out var p)||p.BranchId!=b.Id||p.Week.Count!=7||!p.Week.Any(d=>d.IsOpen&&d.Periods.Any(r=>r.OpenMinute<r.CloseMinute)))errors.Add("EXISTING_SCHEDULE_REQUIRES_REVIEW");
   }
   else if(booked.Contains(b.Id))errors.Add("EXISTING_BOOKINGS_REQUIRE_HOURS_REVIEW");
   if(target.Any(s=>s.OperatingScheduleId is Guid p&&(!byPlan.TryGetValue(p,out var own)||own.BranchId!=b.Id)))errors.Add("SERVICE_SCHEDULE_REQUIRES_REVIEW");
   if(b.Capacity is <1||b.AssistanceCapacity is <0||b.MinAdvanceMinutes is <0||b.MaxAdvanceDays is <0||b.PendingHoldMinutes is <1 or >43200)errors.Add("INVALID_EXISTING_BRANCH_POLICY");
   rows.Add(new(b.Id,b.Name,o.Name,target.Length,b.OperatingScheduleId is null,errors));
  }
  var digest=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{
   scope,approvedGrant,grants=grants.Values.OrderBy(g=>g.OrganizationId),branchCounts=branchCounts.OrderBy(p=>p.Key),memberCounts=memberCounts.OrderBy(p=>p.Key),branches=branches.Select(b=>new{b.Id,b.Version,b.HoursRevision,b.OperatingScheduleId,b.Active,b.IsPublished,b.Status,b.Capacity,b.AssistanceCapacity,b.MinAdvanceMinutes,b.MaxAdvanceDays,b.PendingHoldMinutes,OrganizationVersion=b.Organization.Version,OrganizationStatus=b.Organization.Status,b.Organization.ApprovalStatus}),
   services=services.Select(s=>new{s.Id,s.Version,s.BranchId,s.OrganizationId,s.DurationMinutes,s.Capacity,s.BufferMinutes,s.ConfiguredById,s.OperatingScheduleId,s.Active,s.Available,s.IsPublished,s.IsRemoved,s.Status}),
   subscriptions=subscriptions.Select(s=>new{s.Id,s.Version,s.Status,s.StartDate,s.EndDate,s.NonExpiring,booking=s.Entitlements?.BookingManagement}),
   plans=plans.Select(p=>new{p.Id,p.BranchId,p.ContentHash,week=p.Week.OrderBy(d=>d.Day).Select(d=>new{d.Day,d.IsOpen,periods=d.Periods.OrderBy(r=>r.Position).Select(r=>new{r.Position,r.OpenMinute,r.CloseMinute})}),special=p.SpecialDays.OrderBy(d=>d.Date).Select(d=>new{d.Id,d.Date,d.IsClosed,d.Note,periods=d.Periods.OrderBy(r=>r.Position).Select(r=>new{r.Position,r.OpenMinute,r.CloseMinute})}),closures=p.Closures.OrderBy(d=>d.Date).Select(d=>d.Date)}).OrderBy(p=>p.Id),pending,future=future.Order(),rows
  })));
  return new(branches,services,plans,new(scope,digest,branches.Count,rows.Sum(r=>r.Services),branches.Count>0&&rows.All(r=>r.Blockers.Count==0),rows){Grants=grants.Values.OrderBy(g=>g.OrganizationId).ToArray(),ExcludedBranches=allCount-branches.Count});
 }
 public static bool IsTarget(TicketService s)=>s.Active&&s.Available&&s.IsPublished&&!s.IsRemoved&&s.Status=="published";
 public static bool ValidNumbers(TicketService s)=>s.DurationMinutes is >=15 and <=120&&s.Capacity is >=1 and <=100&&s.BufferMinutes is >=0 and <=120;
 public async Task<BulkBookingPreview> PreviewAsync(string scope,CancellationToken ct,bool approvedGrant=false)
 {
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var loaded=await Load(scope,false,approvedGrant,ct);await tx.CommitAsync(ct);return loaded.Preview;
 }
 public async Task<(int Branches,int Services,int Schedules,int Grants,int ReusedSchedules)> ApplyAsync(string actor,Guid command,string scope,string fingerprint,Func<CancellationToken,Task> verifyBackup,CancellationToken ct,bool approvedGrant=false)
 {
  var first=await PreviewAsync(scope,ct,approvedGrant);
  if(first.Fingerprint!=fingerprint)throw new ResourceFailure(412,"STALE_BATCH","Data changed; preview again.");
  if(!first.CanApply)throw new ResourceFailure(409,"BATCH_BLOCKED","Missing requirements; no branches or services were changed.");
  if(await db.Set<AuditEvent>().AnyAsync(e=>e.Id==command,ct))throw new ResourceFailure(409,"BATCH_ALREADY_APPLIED","This batch has already been applied. Preview again.");
  await verifyBackup(ct); // The application supplies a real checksum backup + VERIFYONLY.
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var loaded=await Load(scope,true,approvedGrant,ct);
  if(loaded.Preview.Fingerprint!=fingerprint||!loaded.Preview.CanApply)throw new ResourceFailure(412,"STALE_BATCH","Data changed during backup; nothing applied.");
  if(await db.Set<AuditEvent>().AnyAsync(e=>e.Id==command,ct))throw new ResourceFailure(409,"BATCH_ALREADY_APPLIED","Batch already applied.");
  var now=clock.GetUtcNow();var schedules=0;var reused=0;var changedServices=0;var settings=ConfirmedHours();
  foreach(var grant in loaded.Preview.Grants)
  {
   var subscription=new Subscription{Id=Guid.NewGuid(),OrganizationId=grant.OrganizationId,Origin="admin-grant",Status="active",StartDate=now,EndDate=null,NonExpiring=true,UpdatedAt=now,Version=Guid.NewGuid(),Entitlements=new(){Branches=grant.BranchLimit,OrganizationUsers=grant.OrganizationUserLimit,AiAnalysesPerMonth=0,ServiceManagement=false,BookingManagement=true,QueueManagement=false,AccessibilityEvidence=false,Reporting=false,AuditHistory=false}};
   subscription.Entitlements.SubscriptionId=subscription.Id;db.Add(subscription);
   db.Add(new SubscriptionGrantHistory{Id=Guid.NewGuid(),SubscriptionId=subscription.Id,ActorId=actor,Reason="Owner-approved booking-only non-expiring Admin grant; no payment or additional features.",At=now,StartDate=now,EndDate=null,NonExpiring=true,Branches=grant.BranchLimit,OrganizationUsers=grant.OrganizationUserLimit,AiAnalysesPerMonth=0,BookingManagement=true});
   db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor,Action="grant-booking-only",ResourceType="subscription",ResourceId=subscription.Id.ToString(),Reason="Explicitly confirmed bulk booking-only grant. Existing branch count and active-member count (minimum one) limits; no payment.",OccurredAt=now});
  }
  foreach(var b in loaded.Branches)
  {
   if(b.OperatingScheduleId is null)
   {
    var prior=loaded.Plans.Where(p=>p.BranchId==b.Id&&p.CreatedById==actor&&MatchesConfirmedHours(p)).OrderByDescending(p=>p.CreatedAt).ThenBy(p=>p.Id).FirstOrDefault();
    if(prior is not null){b.OperatingScheduleId=prior.Id;reused++;}
    else {var plan=BranchHours.Plan(actor,b.Id,settings);db.Add(plan);b.OperatingScheduleId=plan.Id;schedules++;}
    b.HoursRevision++;
   }
   b.BookingEnabled=true;b.Version=Guid.NewGuid();b.UpdatedAt=now;
   db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor,Action="bulk-enable-branch-booking",ResourceType="branch",ResourceId=b.Id.ToString(),Reason="Owner-confirmed Sun-Thu 09:00-17:00 Asia/Amman for missing hours; existing service numbers and existing schedules preserved.",OccurredAt=now});
  }
  foreach(var s in loaded.Services.Where(IsTarget))
  {
   // Record the real authenticated review without changing numerical values or
   // claiming independent official-source/organization-ownership verification.
   s.ConfiguredById=actor;s.ConfiguredAt=now;s.Version=Guid.NewGuid();changedServices++;
   db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=actor,Action="bulk-review-booking-service",ResourceType="ticket-service",ResourceId=s.Id.ToString(),Reason="Admin confirmed existing duration, capacity and buffer; other fields preserved.",OccurredAt=now});
  }
  db.Add(new AuditEvent{Id=command,ActorId=actor,Action="bulk-booking-activation",ResourceType="booking-activation",ResourceId=command.ToString(),Reason=$"scope={scope}; branches={loaded.Branches.Count}; services={changedServices}; schedules={schedules}; reused-schedules={reused}; booking-only-grants={loaded.Preview.Grants.Count}; preview={fingerprint}",OccurredAt=now});
  await db.SaveChangesAsync(ct);
  // Verify persisted rows within the same transaction, not tracked in-memory
  // values. Any mismatch rolls back schedules, grants and audits together.
  var branchIds=loaded.Branches.Select(b=>b.Id).ToArray();
  var saved=await db.Set<Branch>().AsNoTracking().Where(b=>branchIds.Contains(b.Id)).Select(b=>new{b.Id,b.BookingEnabled,b.OperatingScheduleId,b.HoursRevision}).ToDictionaryAsync(b=>b.Id,ct);
  if(loaded.Branches.Any(b=>!saved.TryGetValue(b.Id,out var row)||!row.BookingEnabled||row.OperatingScheduleId!=b.OperatingScheduleId||row.HoursRevision!=b.HoursRevision))throw new ResourceFailure(409,"PERSISTENCE_NOT_CONFIRMED","Branch persistence did not match the batch. All changes rolled back.");
  var expectedServices=loaded.Services.Where(IsTarget).ToArray();var serviceIds=expectedServices.Select(s=>s.Id).ToArray();
  var savedServices=await db.Set<TicketService>().AsNoTracking().Where(s=>serviceIds.Contains(s.Id)).Select(s=>new{s.Id,s.ConfiguredById,s.DurationMinutes,s.Capacity,s.BufferMinutes}).ToDictionaryAsync(s=>s.Id,ct);
  if(expectedServices.Any(s=>!savedServices.TryGetValue(s.Id,out var row)||row.ConfiguredById!=actor||row.DurationMinutes!=s.DurationMinutes||row.Capacity!=s.Capacity||row.BufferMinutes!=s.BufferMinutes))throw new ResourceFailure(409,"PERSISTENCE_NOT_CONFIRMED","Service persistence did not match the batch. All changes rolled back.");
  await tx.CommitAsync(ct);return(loaded.Branches.Count,changedServices,schedules,loaded.Preview.Grants.Count,reused);
 }
 public static bool MatchesConfirmedHours(OperatingSchedule p)=>p.SpecialDays.Count==0&&p.Closures.Count==0&&p.Week.Count==7&&Enumerable.Range(0,7).All(day=>p.Week.Count(d=>d.Day==day)==1&&p.Week.Any(d=>d.Day==day&&(day<5?d.IsOpen&&d.Periods.Count==1&&d.Periods.All(r=>r.OpenMinute==540&&r.CloseMinute==1020):!d.IsOpen&&d.Periods.Count==0)));
}
