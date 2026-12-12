using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Catalog;
using Wusool.Web.AI;
namespace Wusool.Web.Controllers.Api;

/// <summary>
/// Organization "AI analysis" for a branch: the local AI reads the branch's own photos (branch media, catalog images,
/// a frame from uploaded video) together with the features the organization reported, and the result is stored per branch.
/// Reported features count before admin verification but stay labelled unverified. Not a certification.
/// </summary>
public sealed partial class BranchAiController
{
    const string InsightState = "branch-insight";
    static readonly JsonSerializerOptions InsightJson = new(JsonSerializerDefaults.Web);

    async Task<List<ReportedFeature>> ReportedFeaturesAsync(Guid id, CancellationToken ct)
    {
        var definitions = await db.Set<AccessibilityFeature>().AsNoTracking().OrderBy(f => f.Code).Select(f => new { f.Id, f.Code, f.Name }).ToListAsync(ct);
        var rows = await db.Set<BranchFacility>().AsNoTracking().Where(f => f.BranchId == id).Select(f => new { f.FeatureId, f.Available, f.VerifiedAt, f.VerifiedById, f.EvidenceMediaId }).ToListAsync(ct);
        var lookup = rows.ToDictionary(r => r.FeatureId);
        return definitions.Select(d =>
        {
            var r = lookup.GetValueOrDefault(d.Id);
            return new ReportedFeature(d.Code, d.Name, r?.Available, r?.VerifiedAt != null && r.VerifiedById != null, r?.EvidenceMediaId != null);
        }).ToList();
    }

    /// <summary>Up to three readable images of this branch: reference/map photos, catalog images, then video frames.</summary>
    async Task<List<byte[]>> BranchPhotosAsync(Guid id, CancellationToken ct)
    {
        var photos = new List<byte[]>();
        var assets = await (from link in db.Set<BranchMedia>().AsNoTracking()
                            join m in db.MediaAssets.AsNoTracking() on link.MediaAssetId equals m.Id
                            where link.BranchId == id && m.StorageKey != null && (m.AvailabilityState == "private-branch-vision" || m.AvailabilityState == "private-vision-library")
                            orderby m.CreatedAt descending
                            select m).Take(12).ToListAsync(ct);
        var catalog = await db.MediaAssets.AsNoTracking().Where(m => m.CatalogBranchId == id && m.StorageKey != null).OrderByDescending(m => m.CreatedAt).Take(6).ToListAsync(ct);
        foreach (var m in assets.Where(a => a.ContentType != "video/mp4").Concat(catalog))
        {
            if (photos.Count >= 3) break;
            if (m.ContentHash is null || m.ContentType is null || m.OriginalName is null) continue;
            try
            {
                var bytes = await files.ReadAsync(m.StorageKey!, ct);
                if (bytes.LongLength != m.Length || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes), m.ContentHash)) continue;
                VisionImages.Validate(m.OriginalName, m.ContentType, bytes);
                photos.Add(bytes);
            }
            catch (Exception e) when (e is ResourceFailure or IOException) { }
        }
        foreach (var m in assets.Where(a => a.ContentType == "video/mp4"))
        {
            if (photos.Count >= 3) break;
            try { photos.AddRange((await video.Extract(m.StorageKey!, ct)).Take(3 - photos.Count)); }
            catch (Exception e) when (e is ResourceFailure or IOException or InvalidOperationException) { }
        }
        return photos;
    }

    static object FeatureView(ReportedFeature f) => new { f.Code, f.Name, f.Available, f.Verified, f.HasPhoto, credit = f.Available is null || BranchAccessScore.Neutral.Contains(f.Code) ? (decimal?)null : BranchAccessScore.Credit(f) };

    /// <summary>
    /// Score as of now: the stored AI photo estimate combined with the features as they are currently saved,
    /// so marking a feature available/unavailable (or linking its photo) moves the score immediately.
    /// </summary>
    static object? Current(string? latestJson, IReadOnlyCollection<ReportedFeature> features)
    {
        int? ai = null; var analyzed = false;
        if (latestJson is not null)
        {
            try
            {
                using var doc = JsonDocument.Parse(latestJson); analyzed = true;
                if (doc.RootElement.TryGetProperty("aiScore", out var a) && a.ValueKind == JsonValueKind.Number) ai = a.GetInt32();
            }
            catch (JsonException) { }
        }
        var fs = BranchAccessScore.Features(features);
        var score = BranchAccessScore.Combine(ai, fs.Score);
        if (!analyzed && score is null) return null;
        return new { score, band = BranchAccessScore.Band(score), aiScore = ai, featureScore = fs.Score, featureSummary = fs, analyzed };
    }

    static object? ReadInsight(string? json)
    {
        if (json is null) return null;
        try { return JsonSerializer.Deserialize<JsonElement>(json, InsightJson); } catch (JsonException) { return null; }
    }

    [HttpGet("/api/branches/{id:guid}/ai/insight")]
    public Task<IActionResult> Insight(Guid id, CancellationToken ct) => Run(async () =>
    {
        await Scope(id, false, ct);
        var features = await ReportedFeaturesAsync(id, ct);
        var latest = await db.Set<AiAnalysisJob>().AsNoTracking().Where(j => j.BranchId == id && j.State == InsightState && j.ResultJson != null)
            .OrderByDescending(j => j.CompletedAt).Select(j => j.ResultJson).FirstOrDefaultAsync(ct);
        return Ok(new { features = features.Select(FeatureView), featureScore = BranchAccessScore.Features(features), latest = ReadInsight(latest), current = Current(latest, features) });
    });

    /// <summary>Latest stored analysis for every branch of the caller's organization (branch list badges).</summary>
    [HttpGet("/api/branches/ai/insights")]
    public Task<IActionResult> Insights(CancellationToken ct) => Run(async () =>
    {
        var context = await access.ContextAsync(Actor, ct);
        if (context is null || context.OrganizationStatus != "active" || context.ApprovalStatus != "approved") return StatusCode(403, new { code = "ORGANIZATION_REQUIRED" });
        var branches = await db.Set<Branch>().AsNoTracking().Where(b => b.OrganizationId == context.OrganizationId && !b.IsDeleted).Select(b => new { b.Id, b.Name }).ToListAsync(ct);
        var ids = branches.Select(b => b.Id).ToArray();
        var jobs = await db.Set<AiAnalysisJob>().AsNoTracking().Where(j => j.BranchId != null && ids.Contains(j.BranchId.Value) && j.State == InsightState && j.ResultJson != null)
            .Select(j => new { j.BranchId, j.CompletedAt, j.ResultJson }).ToListAsync(ct);
        var latest = jobs.GroupBy(j => j.BranchId!.Value).ToDictionary(g => g.Key, g => g.OrderByDescending(j => j.CompletedAt).First().ResultJson);
        var items = new List<object>();
        foreach (var b in branches)
        {
            var json = latest.GetValueOrDefault(b.Id);
            items.Add(new { branchId = b.Id, b.Name, latest = ReadInsight(json), current = Current(json, await ReportedFeaturesAsync(b.Id, ct)) });
        }
        return Ok(new { items });
    });

    [HttpPost("/api/branches/{id:guid}/ai/insight")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("ai-insight")]
    public Task<IActionResult> RunInsight(Guid id, [FromQuery] string? lang, CancellationToken ct) => Run(async () =>
    {
        await Scope(id, true, ct);
        var language = lang == "ar" ? "ar" : "en";
        var branch = await db.Set<Branch>().AsNoTracking().Where(b => b.Id == id && !b.IsDeleted)
            .Select(b => new { b.Name, b.City, b.Address, Org = b.Organization.Name }).SingleOrDefaultAsync(ct)
            ?? throw new ResourceFailure(404, "BRANCH_NOT_FOUND", "Branch unavailable.");
        var features = await ReportedFeaturesAsync(id, ct);
        var featureScore = BranchAccessScore.Features(features);
        var photos = await BranchPhotosAsync(id, ct);
        if (photos.Count == 0 && featureScore.Score is null)
            throw new ResourceFailure(422, "NOTHING_TO_ANALYZE", "Add branch photos or mark which accessibility features are available, then analyze again.");

        BranchInsight? ai = null; string? aiError = null;
        if (photos.Count > 0)
        {
            var context = string.Join("\n", new[]
            {
                $"Organization: {branch.Org}", $"Branch: {branch.Name} — {branch.Address}, {branch.City}",
                "Reported accessibility features: " + (features.All(f => f.Available is null) ? "none reported" :
                    string.Join(", ", features.Where(f => f.Available is not null).Select(f => $"{f.Code}={(f.Available == true ? "yes" : "no")}{(f.Verified ? " (verified)" : " (unverified)")}")))
            });
            var insight = HttpContext.RequestServices.GetRequiredService<IWusoolBranchInsight>();
            try { ai = await insight.Analyze(photos, context, language, ct); }
            catch (ResourceFailure e) when (featureScore.Score is not null && e.Status >= 500) { aiError = e.Code; }
        }
        var score = BranchAccessScore.Combine(ai?.Score, featureScore.Score);
        var now = DateTimeOffset.UtcNow;
        var result = new
        {
            score, band = BranchAccessScore.Band(score), aiScore = ai?.Score, featureScore = featureScore.Score, featureSummary = featureScore,
            features = features.Select(FeatureView),
            summary = ai?.Summary, aiFeatures = ai?.Features ?? [], strengths = ai?.Strengths ?? [], concerns = ai?.Concerns ?? [], tips = ai?.Tips ?? [],
            photos = photos.Count, aiError, language, analyzedAt = now, model = ai is null ? null : "Local Python vision",
            note = language == "ar"
                ? "تقدير بالذكاء الاصطناعي من صور الفرع والميزات التي أدخلتها المؤسسة. الميزات غير الموثقة محسوبة لكنها بانتظار مراجعة الإدارة. ليس شهادة رسمية."
                : "AI estimate from the branch photos and the features your organization reported. Unverified features are counted but await admin review. Not a certification."
        };
        db.Add(new AiAnalysisJob { BranchId = id, UserId = Actor, State = InsightState, ProviderReference = ai is null ? "features-only" : "python-vision", ResultJson = JsonSerializer.Serialize(result, InsightJson), CompletedAt = now, CreatedAt = now, UpdatedAt = now });
        Audit("branch-ai-insight", id.ToString());
        await db.SaveChangesAsync(ct);
        return Ok(ReadInsight(JsonSerializer.Serialize(result, InsightJson)));
    });
}
