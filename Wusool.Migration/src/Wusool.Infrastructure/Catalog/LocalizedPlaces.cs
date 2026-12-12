using Microsoft.EntityFrameworkCore;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Catalog;

/// <summary>
/// English address/city stored on the canonical LocalizedTexts rows (migration LocalizedTextAddressCity).
/// The v136_* compatibility views do not expose these columns, so they are read directly, by kind.
/// </summary>
internal static class LocalizedPlaces
{
    public sealed class Row
    {
        public Guid TargetId { get; set; }
        public string? Address { get; set; }
        public string? City { get; set; }
    }

    /// <param name="kind">LocalizedTexts.ResourceKind: "branch" or "organization".</param>
    public static async Task<Dictionary<Guid, Row>> EnglishAsync(WusoolDbContext db, string kind, CancellationToken ct)
    {
        var rows = await db.Database
            .SqlQuery<Row>($"SELECT TargetId, Address, City FROM dbo.LocalizedTexts WHERE ResourceKind = {kind} AND Language = N'en' AND (Address IS NOT NULL OR City IS NOT NULL)")
            .ToListAsync(ct);
        return rows.GroupBy(r => r.TargetId).ToDictionary(g => g.Key, g => g.First());
    }
}
