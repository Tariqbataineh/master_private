using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Billing;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Billing;
using Wusool.Infrastructure.Persistence;
using Subscription = Wusool.Domain.Billing.Subscription;
using Invoice = Wusool.Domain.Schema.Billing.Invoice;

namespace Wusool.Infrastructure.Payments;

/// <summary>Server-computed price for adding branches to the current paid term.</summary>
public sealed record BranchAddOnQuote(
    Guid SubscriptionId, string Origin, string PlanCode, int PeriodMonths, Guid PriceId,
    int CurrentBranches, int AddBranches, int TotalBranches, int UsedBranches,
    decimal TermUnitAmount, decimal UnitAmount, decimal Total, string Currency,
    int TermDays, int RemainingDays, DateTimeOffset StartDate, DateTimeOffset EndDate);

/// <summary>
/// Mid-term "add branches": the organization pays only for the new branches, prorated to the
/// remaining days of its active paid subscription, and the new branches end on the same date.
/// Capacity is the MAX of active subscriptions' branch entitlements, so the existing paid
/// subscription is upgraded in place instead of creating a second subscription.
/// Add-on invoices are recognised by their number prefix (no schema change).
/// </summary>
public static class BranchAddOns
{
    public const string StripePrefix = "STRIPE-ADDON-", CliqPrefix = "CLIQ-ADDON-";
    public const int MaxBranches = 100;
    public const decimal MinimumUnit = 1.00m;

    public static bool IsAddOn(string? invoiceNumber) =>
        invoiceNumber is not null && (invoiceNumber.StartsWith(StripePrefix, StringComparison.Ordinal) || invoiceNumber.StartsWith(CliqPrefix, StringComparison.Ordinal));

    static ResourceFailure Invalid(string code, string message, int status = 409) => new(status, code, message);

    public static string TierCode(int branches) => branches <= 1 ? "wusool-branches-starter" : branches <= 5 ? "wusool-branches-business" : "wusool-branches-enterprise";

    /// <summary>Whole days of the purchased term (at least 1).</summary>
    public static int TermDays(DateTimeOffset start, DateTimeOffset end) => Math.Max(1, (int)Math.Round((end - start).TotalDays, MidpointRounding.AwayFromZero));

    /// <summary>Remaining days, counting a started day as a full day, capped at the term.</summary>
    public static int RemainingDays(DateTimeOffset start, DateTimeOffset end, DateTimeOffset now) =>
        Math.Clamp((int)Math.Ceiling((end - now).TotalDays), 0, TermDays(start, end));

    /// <summary>Per-branch price for the rest of the term: termUnit × remaining ÷ termDays, rounded up to 0.01 JOD, minimum 1.00.</summary>
    public static decimal ProratedUnit(decimal termUnit, int termDays, int remainingDays)
    {
        if (termUnit <= 0 || termDays < 1 || remainingDays < 1 || remainingDays > termDays) throw Invalid("ADDON_TERM_INVALID", "The current term cannot be prorated.", 400);
        var raw = termUnit * remainingDays / termDays;
        var unit = Math.Ceiling(raw * 100m) / 100m;
        return Math.Min(termUnit, Math.Max(MinimumUnit, unit));
    }

    /// <summary>The organization's current active paid (sandbox) subscription, if any.</summary>
    public static Task<Subscription?> ActivePaidAsync(WusoolDbContext db, Guid org, DateTimeOffset now, CancellationToken ct, bool track = false)
    {
        var q = db.Set<Subscription>().Include(s => s.Entitlements)
            .Where(s => s.OrganizationId == org && (s.Origin == "stripe-sandbox" || s.Origin == "cliq-sandbox") && s.Status == "active" && s.EndDate > now)
            .OrderByDescending(s => s.EndDate);
        return (track ? q : q.AsNoTracking()).FirstOrDefaultAsync(ct);
    }

    public static async Task<BranchAddOnQuote> QuoteAsync(WusoolDbContext db, Guid org, int add, DateTimeOffset now, CancellationToken ct)
    {
        if (add < 1 || add > MaxBranches) throw Invalid("INVALID_BRANCH_COUNT", "Choose between 1 and 100 additional branches.", 400);
        var sub = await ActivePaidAsync(db, org, now, ct)
            ?? throw Invalid("NO_ACTIVE_SUBSCRIPTION", "Adding branches requires an active paid subscription. Choose a plan instead.");
        var end = sub.EndDate!.Value;
        // The per-branch term price comes from the subscription's original paid invoice, never from the browser.
        var termUnit = await (from i in db.Set<Invoice>().AsNoTracking()
                              join l in db.Set<InvoiceLine>().AsNoTracking() on i.Id equals l.InvoiceId
                              where i.SubscriptionId == sub.Id && i.State == "paid" && l.Position == 1
                                  && !i.Number.StartsWith(StripePrefix) && !i.Number.StartsWith(CliqPrefix)
                              orderby i.IssuedAt
                              select (decimal?)l.UnitAmount).FirstOrDefaultAsync(ct)
            ?? throw Invalid("ADDON_TERM_INVALID", "The current subscription has no paid term price.");
        var months = termUnit switch { 75m => 1, 810m => 12, _ => throw Invalid("ADDON_TERM_INVALID", "The current subscription price is not a configured branch price.") };
        var current = sub.Entitlements.Branches;
        var total = current + add;
        if (total > MaxBranches) throw Invalid("BRANCH_LIMIT_EXCEEDED", $"A subscription can include at most {MaxBranches} branches.", 400);
        var termDays = TermDays(sub.StartDate, end);
        var remaining = RemainingDays(sub.StartDate, end, now);
        if (remaining < 1) throw Invalid("NO_ACTIVE_SUBSCRIPTION", "The current term has ended.");
        var unit = ProratedUnit(termUnit, termDays, remaining);
        var code = TierCode(total);
        var cycles = months == 1 ? new[] { "monthly" } : new[] { "annual", "annually", "yearly" };
        var price = await (from p in db.Set<PlanPrice>().AsNoTracking()
                           join pl in db.Set<SubscriptionPlan>().AsNoTracking() on p.PlanId equals pl.Id
                           where pl.Code == code && pl.Enabled && p.Currency == "JOD" && cycles.Contains(p.BillingCycle.ToLower())
                               && (p.ValidFrom == null || p.ValidFrom <= now) && (p.ValidTo == null || p.ValidTo > now)
                           select new { p.Id, p.Amount }).FirstOrDefaultAsync(ct)
            ?? throw Invalid("PRICE_UNAVAILABLE", "No configured price exists for the upgraded plan.", 404);
        var used = await db.Set<Branch>().AsNoTracking().CountAsync(b => b.OrganizationId == org && b.Active && !b.IsDeleted, ct);
        return new(sub.Id, sub.Origin, code, months, price.Id, current, add, total, used, termUnit, unit, checked(unit * add), "JOD", termDays, remaining, sub.StartDate, end);
    }

    /// <summary>Adds the paid branches to the subscription; dates and status are never changed.</summary>
    public static async Task ApplyAsync(WusoolDbContext db, Subscription sub, decimal paidQuantity, DateTimeOffset now, CancellationToken ct)
    {
        if (paidQuantity < 1 || paidQuantity != decimal.Truncate(paidQuantity)) return;
        var quantity = (int)Math.Min(paidQuantity, MaxBranches);
        var total = Math.Min(MaxBranches, sub.Entitlements.Branches + quantity);
        var plan = await db.Set<SubscriptionPlan>().AsNoTracking().SingleOrDefaultAsync(p => p.Code == TierCode(total), ct);
        if (plan is not null)
        {
            var rows = await db.Set<PlanEntitlement>().AsNoTracking().Where(e => e.PlanId == plan.Id).ToListAsync(ct);
            try
            {
                var tier = StripeBilling.Entitlements(rows, sub.Id);
                var e = sub.Entitlements;
                e.OrganizationUsers = Math.Max(e.OrganizationUsers, tier.OrganizationUsers);
                e.AiAnalysesPerMonth = Math.Max(e.AiAnalysesPerMonth, tier.AiAnalysesPerMonth);
                e.ServiceManagement |= tier.ServiceManagement; e.BookingManagement |= tier.BookingManagement; e.QueueManagement |= tier.QueueManagement;
                e.AccessibilityEvidence |= tier.AccessibilityEvidence; e.Reporting |= tier.Reporting; e.AuditHistory |= tier.AuditHistory;
            }
            catch (ResourceFailure) { /* Keep existing features; branch capacity is what was paid for. */ }
            sub.PlanId = plan.Id;
        }
        sub.Entitlements.Branches = total;
        sub.UpdatedAt = now; sub.Version = Guid.NewGuid();
    }
}
