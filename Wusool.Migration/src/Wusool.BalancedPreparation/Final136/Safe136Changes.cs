using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Bookings;
using Wusool.Domain.Billing;
namespace Wusool.BalancedPreparation.Final136;

/// <summary>Prepared tracked changes, not authorization or workflow decisions.
/// Existing application services must first authorize and validate transitions in their transaction.
/// Safe136DbContext cannot save: these methods cannot activate the new schema.</summary>
public static class Safe136Changes
{
 public static void Proposal(Safe136DbContext db,Booking authorizedBooking,BookingProposal? value,Guid expectedVersion,DateTimeOffset now)
 {
  var e=db.Entry(authorizedBooking);
  if(e.State!=EntityState.Unchanged)throw new InvalidOperationException("Load a fresh, authorized tracked booking first.");
  if(authorizedBooking.Version!=expectedVersion)throw new DbUpdateConcurrencyException("Stale booking version.");
  if(value!=null&&(value.BookingId!=authorizedBooking.Id))throw new ArgumentException("Invalid proposal snapshot.");
  Set("ProposalPresent",value!=null);Set("ProposalBranchId",value?.BranchId);Set("ProposalOrganizationId",value?.OrganizationId);Set("ProposalServiceId",value?.ServiceId);
  Set("ProposalDate",value?.Date);Set("ProposalTime",value?.Time);Set("ProposalRequiresAssistant",value?.RequiresAssistant);Set("ProposalReason",value?.Reason);Set("ProposalCreatedAt",value?.CreatedAt);Set("ProposalExpiresAt",value?.ExpiresAt);
  e.Property(b=>b.Version).OriginalValue=expectedVersion;authorizedBooking.Version=Guid.NewGuid();authorizedBooking.UpdatedAt=now;
  void Set(string name,object? v)=>e.Property(name).CurrentValue=v;
 }
 public static void Entitlements(Safe136DbContext db,Subscription authorizedSubscription,SubscriptionEntitlements? value,Guid expectedVersion,DateTimeOffset now)
 {
  var e=db.Entry(authorizedSubscription);
  if(e.State!=EntityState.Unchanged)throw new InvalidOperationException("Load a fresh, authorized tracked subscription first.");
  if(authorizedSubscription.Version!=expectedVersion)throw new DbUpdateConcurrencyException("Stale subscription version.");
  if(value!=null&&(value.SubscriptionId!=authorizedSubscription.Id||value.Branches<1||value.OrganizationUsers<1||value.AiAnalysesPerMonth<0))throw new ArgumentException("Invalid entitlement snapshot.");
  Set("EntitlementPresent",value!=null);Set("EntitlementBranches",value?.Branches);Set("EntitlementOrganizationUsers",value?.OrganizationUsers);Set("EntitlementAiAnalysesPerMonth",value?.AiAnalysesPerMonth);
  Set("EntitlementServiceManagement",value?.ServiceManagement);Set("EntitlementBookingManagement",value?.BookingManagement);Set("EntitlementQueueManagement",value?.QueueManagement);Set("EntitlementAccessibilityEvidence",value?.AccessibilityEvidence);Set("EntitlementReporting",value?.Reporting);Set("EntitlementAuditHistory",value?.AuditHistory);
  e.Property(s=>s.Version).OriginalValue=expectedVersion;authorizedSubscription.Version=Guid.NewGuid();authorizedSubscription.UpdatedAt=now;
  // Deliberately does NOT set Status, dates, invoice, payment or provider state.
  void Set(string name,object? v)=>e.Property(name).CurrentValue=v;
 }
 public static Dictionary<string,object> BookingNeed(Wusool.Domain.Schema.Bookings.BookingSupportNeed source)=>Need("booking",source.Id,source.BookingId,source.Kind,source.Version,source.CreatedAt,source.UpdatedAt);
 public static Dictionary<string,object> InterviewNeed(Wusool.Domain.Schema.Recruitment.InterviewSupport source)=>Need("interview",source.Id,source.InterviewId,source.Kind,source.Version,source.CreatedAt,source.UpdatedAt);
 private static Dictionary<string,object> Need(string scope,Guid id,Guid parent,string kind,Guid version,DateTimeOffset created,DateTimeOffset updated)=>new()
 { ["ScopeKind"]=scope,["Id"]=id,[scope=="booking"?"BookingId":"InterviewId"]=parent,["NeedKind"]=kind,["Version"]=version,["CreatedAt"]=created,["UpdatedAt"]=updated };
}

