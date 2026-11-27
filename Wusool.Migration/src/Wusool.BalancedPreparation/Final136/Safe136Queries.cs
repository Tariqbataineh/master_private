using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Bookings;
using Wusool.Domain.Billing;

namespace Wusool.BalancedPreparation.Final136;

/// <summary>SQL-translatable compatibility reads. Offline only. No entity response or client embeddings/ownership.</summary>
public static class Safe136Queries
{
 public static IQueryable<ProposalRead> OwnedProposals(Safe136DbContext db,ClaimsPrincipal principal,int skip,int take)
 {
  var user=principal.FindFirstValue(ClaimTypes.NameIdentifier);
  if(principal.Identity?.IsAuthenticated!=true||!principal.IsInRole("User")||string.IsNullOrWhiteSpace(user))throw new UnauthorizedAccessException();
  Page(skip,take);
  return db.Set<Booking>().AsNoTracking().Where(b=>b.UserId==user&&!b.IsDeleted&&EF.Property<bool>(b,"ProposalPresent"))
   .OrderByDescending(b=>b.CreatedAt).ThenBy(b=>b.Id).Skip(skip).Take(take)
   .Select(b=>new ProposalRead(b.Id,b.Version,
    EF.Property<Guid?>(b,"ProposalBranchId"),EF.Property<Guid?>(b,"ProposalOrganizationId"),EF.Property<Guid?>(b,"ProposalServiceId"),
    EF.Property<DateOnly?>(b,"ProposalDate"),EF.Property<string?>(b,"ProposalTime"),EF.Property<bool?>(b,"ProposalRequiresAssistant"),
    EF.Property<string?>(b,"ProposalReason"),EF.Property<DateTimeOffset?>(b,"ProposalCreatedAt"),EF.Property<DateTimeOffset?>(b,"ProposalExpiresAt")));
 }
 // Scope MUST come from the existing verified billing authority query, not a browser organization ID.
 public static IQueryable<EntitlementRead> Entitlements(IQueryable<Subscription> authorizedSubscriptions)=>authorizedSubscriptions.AsNoTracking()
  .Select(s=>new EntitlementRead(s.Id,s.Version,EF.Property<bool>(s,"EntitlementPresent"),
   EF.Property<int?>(s,"EntitlementBranches"),EF.Property<int?>(s,"EntitlementOrganizationUsers"),EF.Property<int?>(s,"EntitlementAiAnalysesPerMonth"),
   EF.Property<bool?>(s,"EntitlementServiceManagement"),EF.Property<bool?>(s,"EntitlementBookingManagement"),EF.Property<bool?>(s,"EntitlementQueueManagement"),
   EF.Property<bool?>(s,"EntitlementAccessibilityEvidence"),EF.Property<bool?>(s,"EntitlementReporting"),EF.Property<bool?>(s,"EntitlementAuditHistory")));
 public static IQueryable<LocalizedRead> Texts(Safe136DbContext db,IQueryable<Guid> authorizedOrganizations,string kind,string language,int skip,int take)
 {
  if(kind is not ("organization" or "branch" or "catalog-service" or "ticket-service"))throw new ArgumentException("Unknown resource kind.");
  Page(skip,take);
  return db.Set<Dictionary<string,object>>("LocalizedTexts").AsNoTracking()
   .Where(r=>EF.Property<string>(r,"ResourceKind")==kind&&EF.Property<string>(r,"Language")==language&&authorizedOrganizations.Contains(EF.Property<Guid>(r,"OrganizationId")))
   .OrderBy(r=>EF.Property<Guid>(r,"LegacyId")).ThenBy(r=>EF.Property<Guid>(r,"Id")).Skip(skip).Take(take)
   .Select(r=>new LocalizedRead(EF.Property<Guid>(r,"LegacyId"),EF.Property<Guid>(r,"Version"),EF.Property<string>(r,"Name"),EF.Property<string?>(r,"Description"),EF.Property<string?>(r,"Instructions")));
 }
 public static IQueryable<TermRead> Terms(Safe136DbContext db,string ns,int skip,int take)
 {
  if(ns is not ("accessibility-feature" or "service-category"))throw new ArgumentException("Unknown namespace.");Page(skip,take);
  return db.Set<Dictionary<string,object>>("CatalogTerms").AsNoTracking().Where(r=>EF.Property<string>(r,"Namespace")==ns)
   .OrderBy(r=>EF.Property<string>(r,"Code")).ThenBy(r=>EF.Property<Guid>(r,"Id")).Skip(skip).Take(take)
   .Select(r=>new TermRead(EF.Property<Guid>(r,"Id"),EF.Property<Guid>(r,"Version"),EF.Property<string>(r,"Code"),EF.Property<string>(r,"Name"),EF.Property<string?>(r,"Description"),EF.Property<Guid?>(r,"ParentId")));
 }
 public static IQueryable<NeedRead> Needs(Safe136DbContext db,string scope,IQueryable<Guid> authorizedParents,int skip,int take)
 {
  if(scope is not ("booking" or "interview"))throw new ArgumentException("Unknown scope.");Page(skip,take);
  var parent=scope=="booking"?"BookingId":"InterviewId";
  return db.Set<Dictionary<string,object>>("AccommodationNeeds").AsNoTracking()
   .Where(r=>EF.Property<string>(r,"ScopeKind")==scope&&authorizedParents.Contains(EF.Property<Guid?>(r,parent)!.Value))
   .OrderBy(r=>EF.Property<Guid>(r,"Id")).Skip(skip).Take(take)
   .Select(r=>new NeedRead(EF.Property<Guid>(r,"Id"),EF.Property<Guid>(r,"Version"),EF.Property<string>(r,"NeedKind"),EF.Property<DateTimeOffset>(r,"CreatedAt"),EF.Property<DateTimeOffset>(r,"UpdatedAt")));
 }
 private static void Page(int skip,int take){if(skip<0||take is <1 or >100)throw new ArgumentOutOfRangeException(nameof(take));}
}
public sealed record ProposalRead(Guid BookingId,Guid Version,Guid? BranchId,Guid? OrganizationId,Guid? ServiceId,DateOnly? Date,string? Time,bool? RequiresAssistant,string? Reason,DateTimeOffset? CreatedAt,DateTimeOffset? ExpiresAt)
{
 public BookingProposal ToLegacy()=>new(){BookingId=BookingId,BranchId=BranchId??throw Missing(),OrganizationId=OrganizationId??throw Missing(),ServiceId=ServiceId??throw Missing(),Date=Date??throw Missing(),Time=Time??throw Missing(),RequiresAssistant=RequiresAssistant??throw Missing(),Reason=Reason??throw Missing(),CreatedAt=CreatedAt??throw Missing(),ExpiresAt=ExpiresAt??throw Missing()};
 private static InvalidOperationException Missing()=>new("Present proposal has missing data; refuse fabricated defaults.");
}
public sealed record EntitlementRead(Guid SubscriptionId,Guid Version,bool Present,int? Branches,int? OrganizationUsers,int? AiAnalysesPerMonth,bool? ServiceManagement,bool? BookingManagement,bool? QueueManagement,bool? AccessibilityEvidence,bool? Reporting,bool? AuditHistory)
{
 public SubscriptionEntitlements? ToLegacy()=>!Present?null:new(){SubscriptionId=SubscriptionId,Branches=Branches??throw Missing(),OrganizationUsers=OrganizationUsers??throw Missing(),AiAnalysesPerMonth=AiAnalysesPerMonth??throw Missing(),ServiceManagement=ServiceManagement??throw Missing(),BookingManagement=BookingManagement??throw Missing(),QueueManagement=QueueManagement??throw Missing(),AccessibilityEvidence=AccessibilityEvidence??throw Missing(),Reporting=Reporting??throw Missing(),AuditHistory=AuditHistory??throw Missing()};
 private static InvalidOperationException Missing()=>new("Present entitlement snapshot has missing data; refuse invented access.");
}
public sealed record LocalizedRead(Guid Id,Guid Version,string Name,string? Description,string? Instructions);
public sealed record TermRead(Guid Id,Guid Version,string Code,string Name,string? Description,Guid? ParentId);
public sealed record NeedRead(Guid Id,Guid Version,string Kind,DateTimeOffset CreatedAt,DateTimeOffset UpdatedAt);
