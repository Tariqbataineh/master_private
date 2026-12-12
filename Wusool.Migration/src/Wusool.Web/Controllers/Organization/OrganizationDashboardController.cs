using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Bookings;
using Wusool.Domain.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Billing;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Persistence;
using Subscription = Wusool.Domain.Billing.Subscription;

namespace Wusool.Web.Controllers.OrganizationPortal;

// Live organization dashboard: every figure comes from SQL for the caller's own organization.
[Authorize(Roles = "Organization")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrganizationDashboardController(WusoolDbContext db, IOrganizationAccess access) : Controller
{
    static readonly string[] ReviewStates = ["pending", "pending-review", "submitted", "under-review"];

    [HttpGet("/org/actions/topbar")]
    public async Task<IActionResult> Topbar(CancellationToken ct)
    {
        try
        {
            var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (user is null) return Unauthorized();
            var member = await access.ContextAsync(user, ct);
            if (member is null) return Forbid();
            var orgId = member.OrganizationId;
            var topbar = await db.Set<Organization>().AsNoTracking()
                .Where(o => o.Id == orgId && !o.IsDeleted)
                .Select(o => new
                {
                    o.Name,
                    Unread = db.Set<OrganizationNotification>()
                        .Count(n => n.OrganizationId == o.Id && !n.IsDeleted && n.ReadAt == null)
                }).SingleOrDefaultAsync(ct);
            return topbar is null ? NotFound() : Ok(topbar);
        }
        catch (DbException) { return StatusCode(503); }
    }

    [HttpGet("/org/actions/dashboard")]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        try
        {
            var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (user is null) return Unauthorized();
            var member = await access.ContextAsync(user, ct);
            if (member is null) return StatusCode(403, new { code = "MEMBERSHIP_REQUIRED", message = "An active organization membership is required." });
            var orgId = member.OrganizationId;
            var now = DateTimeOffset.UtcNow;

            var org = await db.Set<Organization>().AsNoTracking().Where(o => o.Id == orgId && !o.IsDeleted)
                .Select(o => new { o.Name, o.Type, o.City, o.Status, o.ApprovalStatus }).SingleOrDefaultAsync(ct);
            if (org is null) return NotFound(new { code = "ORGANIZATION_NOT_FOUND", message = "Organization not found." });

            var branches = await db.Set<Branch>().AsNoTracking()
                .Where(b => b.OrganizationId == orgId && !b.IsDeleted && b.Status != "archived")
                .OrderBy(b => b.Name)
                .Select(b => new { b.Id, b.Name, b.City, b.Status, b.IsPublished, b.Active, b.UpdatedAt, b.DetailsComplete })
                .ToListAsync(ct);
            var branchIds = branches.Select(b => b.Id).ToList();

            // Only verified, non-demo assessments count; no score is invented when none exist.
            var scores = branchIds.Count == 0 ? [] : await db.Set<BranchAccessibilityAssessment>().AsNoTracking()
                .Where(a => branchIds.Contains(a.BranchId) && !a.IsDemo && a.VerifiedAt != null && a.Score != null)
                .GroupBy(a => a.BranchId)
                .Select(g => new { BranchId = g.Key, Score = g.OrderByDescending(a => a.VerifiedAt).Select(a => a.Score).First() })
                .ToListAsync(ct);
            var scoreOf = scores.ToDictionary(s => s.BranchId, s => s.Score);
            // Photos/evidence attached per branch (publishing journey: "Accessibility & Photos").
            var mediaOf = branchIds.Count == 0 ? [] : await db.Set<BranchMedia>().AsNoTracking().Where(m => branchIds.Contains(m.BranchId))
                .GroupBy(m => m.BranchId).Select(g => new { BranchId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.BranchId, x => x.Count, ct);

            var upcoming = await db.Set<Booking>().AsNoTracking()
                .Where(b => b.OrganizationId == orgId && (b.Status == "pending" || b.Status == "confirmed" || b.Status == "in-progress") && b.EndsAt > now)
                .CountAsync(ct);

            var today = DateOnly.FromDateTime(now.UtcDateTime.AddHours(3));
            var firstDay = today.AddDays(-89);
            var bookingsByDay = await db.Set<Booking>().AsNoTracking()
                .Where(b => b.OrganizationId == orgId && !b.IsDeleted && b.Date >= firstDay && b.Date <= today)
                .GroupBy(b => b.Date)
                .Select(group => new { date = group.Key, count = group.Count() })
                .OrderBy(day => day.date)
                .ToListAsync(ct);

            var notifications = await db.Set<OrganizationNotification>().AsNoTracking()
                .Where(n => n.OrganizationId == orgId && !n.IsDeleted)
                .OrderByDescending(n => n.CreatedAt).Take(5)
                .Select(n => new { n.Id, n.Type, n.Title, n.Message, n.CreatedAt, read = n.ReadAt != null })
                .ToListAsync(ct);
            var unread = await db.Set<OrganizationNotification>().AsNoTracking()
                .CountAsync(n => n.OrganizationId == orgId && !n.IsDeleted && n.ReadAt == null, ct);

            // Activity recorded against this organization or its branches (both GUID text formats).
            var keys = branchIds.Append(orgId).SelectMany(id => new[] { id.ToString("D"), id.ToString("N") }).ToList();
            var activity = await db.Set<AuditEvent>().AsNoTracking()
                .Where(a => keys.Contains(a.ResourceId))
                .OrderByDescending(a => a.OccurredAt).Take(6)
                .Select(a => new { a.Action, a.ResourceType, a.ResourceId, a.OccurredAt })
                .ToListAsync(ct);
            var names = branches.ToDictionary(b => b.Id.ToString("N"), b => b.Name);
            foreach (var b in branches) names[b.Id.ToString("D")] = b.Name;

            var sub = await db.Set<Subscription>().AsNoTracking().Include(s => s.Entitlements)
                .Where(s => s.OrganizationId == orgId && s.Status == "active" && s.StartDate <= now && (s.NonExpiring || s.EndDate > now))
                .OrderByDescending(s => s.Origin == "admin-grant").ThenByDescending(s => s.EndDate)
                .FirstOrDefaultAsync(ct);
            string? planName = null;
            if (sub?.PlanId is Guid planId)
                planName = await db.Set<SubscriptionPlan>().AsNoTracking().Where(p => p.Id == planId).Select(p => p.Name).SingleOrDefaultAsync(ct);
            var awaitingPayment = await db.Set<Subscription>().AsNoTracking()
                .AnyAsync(s => s.OrganizationId == orgId && s.Status == "awaiting-payment", ct);

            var scored = branches.Where(b => scoreOf.ContainsKey(b.Id)).Select(b => scoreOf[b.Id]!.Value).ToList();
            return Ok(new
            {
                organization = new { name = org.Name, org.Type, org.City, org.Status, org.ApprovalStatus, role = member.MembershipRole },
                stats = new
                {
                    totalBranches = branches.Count,
                    publishedBranches = branches.Count(b => b.IsPublished),
                    pendingReview = branches.Count(b => ReviewStates.Contains(b.Status)),
                    accessibilityScore = scored.Count == 0 ? (decimal?)null : Math.Round(scored.Average(), 0),
                    upcomingVisits = upcoming,
                    unreadNotifications = unread
                },
                branches = branches.Select(b => new { b.Id, b.Name, b.City, b.Status, b.IsPublished, b.DetailsComplete, b.UpdatedAt, mediaCount = mediaOf.TryGetValue(b.Id, out var mc) ? mc : 0, score = scoreOf.TryGetValue(b.Id, out var s) ? s : null }),
                subscription = sub is null ? null : new
                {
                    plan = planName ?? (sub.Origin == "admin-grant" ? "Enterprise grant" : "Subscription"),
                    origin = sub.Origin,
                    status = sub.Status,
                    startDate = sub.StartDate,
                    endDate = sub.NonExpiring ? (DateTimeOffset?)null : sub.EndDate,
                    nonExpiring = sub.NonExpiring,
                    branchCapacity = sub.Entitlements?.Branches,
                    usersCapacity = sub.Entitlements?.OrganizationUsers
                },
                awaitingPayment,
                bookingsByDay,
                bookingTrendEndDate = today,
                notifications,
                activity = activity.Select(a => new { a.Action, a.ResourceType, target = names.TryGetValue(a.ResourceId, out var n) ? n : (a.ResourceType == "organization" ? org.Name : null), a.OccurredAt })
            });
        }
        catch (DbException) { return StatusCode(503, new { code = "DASHBOARD_UNAVAILABLE", message = "Dashboard data is temporarily unavailable." }); }
    }
}
