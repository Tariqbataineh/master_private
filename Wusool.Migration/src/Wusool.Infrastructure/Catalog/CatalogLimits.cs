using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

public static class CatalogLimits
{
    // Organizations without an active subscription keep the original two-branch allowance;
    // a subscription's purchased branch entitlement replaces it.
    public const int BranchesWithoutSubscription = 2, ServicesPerBranch = 4;
    // Mirrors dbo.WusoolServiceKey; representations with the same key count once.
    public static string Key(string name)
    {
        var value=name.Replace('\t',' ').Replace('\r',' ').Replace('\n',' ').Replace('\u00a0',' ').Trim(' ');
        while(value.Contains("  ",StringComparison.Ordinal))value=value.Replace("  "," ",StringComparison.Ordinal);
        return value.ToLowerInvariant();
    }
    public static Task LockOrganization(WusoolDbContext db,Guid id,CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT [Id] FROM [dbo].[Organizations] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={id};",ct);
    public static Task LockBranch(WusoolDbContext db,Guid id,CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT [Id] FROM [dbo].[Branches] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={id};",ct);
    public static async Task EnsureBranch(WusoolDbContext db,Guid organization,Guid? id,bool active,CancellationToken ct)
    {
        if(!active)return;
        var limit=await BranchAllowance(db,organization,ct);
        if(await db.Set<Branch>().CountAsync(b=>b.OrganizationId==organization&&b.Id!=id&&b.Active&&!b.IsDeleted,ct)>=limit)
            throw new ResourceFailure(409,"BRANCH_LIMIT",$"Your subscription allows {limit} active branch{(limit==1?"":"es")}. Upgrade the subscription or deactivate an existing branch first.");
    }
    public static async Task<int> BranchAllowance(WusoolDbContext db,Guid organization,CancellationToken ct) =>
        await ActiveBranchAllowance(db, organization, DateTimeOffset.UtcNow, ct) ?? BranchesWithoutSubscription;

    // A smaller active grant must not reduce capacity purchased on another active subscription.
    // Mirrored by TR_Branches_ActiveCapacity.
    internal static Task<int?> ActiveBranchAllowance(WusoolDbContext db, Guid organization, DateTimeOffset now, CancellationToken ct)
    {
        return db.Set<Wusool.Domain.Billing.Subscription>().AsNoTracking()
            .Where(s => s.OrganizationId == organization && s.Status == "active" && s.StartDate <= now
                && (s.NonExpiring || s.EndDate > now) && s.Entitlements.Branches > 0)
            .Select(s => (int?)s.Entitlements.Branches)
            .MaxAsync(ct);
    }
    public static async Task EnsureServices(WusoolDbContext db,Guid branch,IEnumerable<string>? tickets,IEnumerable<string>? declared,CancellationToken ct)
    {
        var ticketNames=tickets?.ToArray()??await db.Set<TicketService>().AsNoTracking().Where(s=>s.BranchId==branch&&s.Active&&!s.IsRemoved).Select(s=>s.Name).ToArrayAsync(ct);
        var declaredNames=declared?.ToArray()??await db.Set<BranchDeclaredService>().AsNoTracking().Where(s=>s.BranchId==branch&&!s.IsArchived).Select(s=>s.Name).ToArrayAsync(ct);
        if(ticketNames.Concat(declaredNames).Select(Key).Distinct(StringComparer.Ordinal).Count()>ServicesPerBranch)
            throw new ResourceFailure(409,"SERVICE_LIMIT","A branch may have at most four distinct active services total, combining ticket services and declared labels. Matching normalized names count once.");
    }
}
