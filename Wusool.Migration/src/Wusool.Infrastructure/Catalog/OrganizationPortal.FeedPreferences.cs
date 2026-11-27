using System.Data;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;

namespace Wusool.Infrastructure.Catalog;
public sealed partial class OrganizationPortal
{
 public async Task<object> FeedPreferencesAsync(string owner,CancellationToken ct)
 {
  var c=await Context(owner,ct);var emailAvailable=registrationEmail.IsConfigured;return await db.Set<OrganizationMembership>().AsNoTracking().Where(m=>m.UserId==owner&&m.OrganizationId==c.OrganizationId&&m.Active).Select(m=>new{branchReviews=m.NotifyBranchReviews,bookings=m.NotifyBookings,reports=m.NotifyReports,payments=m.NotifyPayments,email=m.NotifyEmail,m.Version,scope="current-membership-feed",emailDeliveryAvailable=emailAvailable}).SingleAsync(ct);
 }
 public async Task<object> SaveFeedPreferencesAsync(string owner,Guid expected,OrganizationFeedPreferences input,CancellationToken ct)
 {
  var c=await Context(owner,ct);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var member=await db.Set<OrganizationMembership>().SingleAsync(m=>m.UserId==owner&&m.OrganizationId==c.OrganizationId&&m.Active,ct);if(member.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Membership preferences changed.");
  member.NotifyBranchReviews=input.BranchReviews;member.NotifyBookings=input.Bookings;member.NotifyReports=input.Reports;member.NotifyPayments=input.Payments;member.NotifyEmail=input.Email;member.Version=Guid.NewGuid();Audit(owner,"save-personal-notification-preferences","organization",c.OrganizationId);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await FeedPreferencesAsync(owner,ct);
 }
}
