using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Billing;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Payments;

// Development-only, additive catalog provisioning. All records live in Wusool_Dev via EF Core.
public static class DynamicBranchPlanSeeder
{
    public static async Task EnsureAsync(WusoolDbContext db, CancellationToken ct)
    {
        var specifications = new[]
        {
            (Code:"wusool-branches-starter", Name:"Starter / 1 branch", Description:"One branch; 75 JOD per branch monthly."),
            (Code:"wusool-branches-business", Name:"Business / up to 5 branches", Description:"Two to five branches; 75 JOD per branch monthly."),
            (Code:"wusool-branches-enterprise", Name:"Enterprise / 6+ branches", Description:"Six to 100 branches; 75 JOD per branch monthly.")
        };
        var now = DateTimeOffset.UtcNow;
        // Keep existing prices untouched. Only insert missing records, never silently change commercial terms.
        foreach (var spec in specifications)
        {
            var plan = await db.Set<SubscriptionPlan>().SingleOrDefaultAsync(x => x.Code == spec.Code, ct);
            if (plan is null)
            {
                plan = new SubscriptionPlan { Code = spec.Code, Name = spec.Name, Description = spec.Description, Enabled = true, CreatedAt = now, UpdatedAt = now };
                db.Add(plan);
                await db.SaveChangesAsync(ct);
            }
            var prices = await db.Set<PlanPrice>().Where(x => x.PlanId == plan.Id).ToListAsync(ct);
            foreach (var priceSpec in new[] { (Cycle:"monthly", Amount:75m), (Cycle:"annual", Amount:810m) })
            {
                if (!prices.Any(x => x.BillingCycle == priceSpec.Cycle && x.Currency == "JOD"))
                    db.Add(new PlanPrice { PlanId = plan.Id, BillingCycle = priceSpec.Cycle, Currency = "JOD", Amount = priceSpec.Amount, CreatedAt = now, UpdatedAt = now });
            }
            var entitlements = await db.Set<PlanEntitlement>().Where(x => x.PlanId == plan.Id).Select(x => x.Code).ToListAsync(ct);
            var entries = new (string Code, long? Limit, bool Enabled)[]
            {
                ("branches",1,true), ("organizationUsers",500,true), ("aiAnalysesPerMonth",100,true),
                ("serviceManagement",null,true), ("bookingManagement",null,true), ("queueManagement",null,true),
                ("accessibilityEvidence",null,true), ("reporting",null,true), ("auditHistory",null,true)
            };
            foreach (var entry in entries)
                if (!entitlements.Contains(entry.Code))
                    db.Add(new PlanEntitlement { PlanId = plan.Id, Code = entry.Code, Limit = entry.Limit, Enabled = entry.Enabled, CreatedAt = now, UpdatedAt = now });
            await db.SaveChangesAsync(ct);
        }
    }
}
