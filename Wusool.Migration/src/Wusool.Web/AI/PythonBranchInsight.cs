using System.Text.Json;
using System.Text.Json.Serialization;
using Wusool.Application.Catalog;

namespace Wusool.Web.AI;

public sealed record InsightFeature(string Key, string Status, string Evidence);
public sealed record BranchInsight(int? Score, string Summary, IReadOnlyList<InsightFeature> Features,
    IReadOnlyList<string> Strengths, IReadOnlyList<string> Concerns, IReadOnlyList<string> Tips);

public interface IWusoolBranchInsight
{
    Task<BranchInsight> Analyze(IReadOnlyList<byte[]> photos, string context, string language, CancellationToken ct);
}

public sealed class PythonBranchInsight(IWusoolVision vision) : IWusoolBranchInsight
{
    public const int MaxPhotos = 2;
    private static readonly string[] Keys = ["entrance", "ramp", "steps", "automaticDoors", "wideDoors",
        "parking", "handrails", "signage", "lighting", "elevator", "seating", "tactilePaving"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public async Task<BranchInsight> Analyze(IReadOnlyList<byte[]> photos, string context, string language, CancellationToken ct)
    {
        if (photos.Count == 0)
            throw new ResourceFailure(404, "NO_PHOTOS", "This branch has no published photos to analyze yet.");
        var evidence = await vision.Analyze(photos.Take(MaxPhotos).ToArray(), ct);
        var ar = language == "ar";
        var features = new List<InsightFeature>();
        if (evidence.Observations.Any(item => item.Kind == "ramp"))
            features.Add(new("ramp", "unclear", ar ? "منحدر محتمل، يحتاج تحقق." : "Possible ramp. Needs verification."));
        if (evidence.Observations.Any(item => item.Kind == "stairs"))
            features.Add(new("steps", "visible", ar ? "أعطى محلل الصور كشفاً لدرج." : "The photo analyzer detected possible stairs."));
        return new(null, ar ? "تحليل من الصور للأبواب والدرج والمنحدرات المحتملة. درجة إتاحة الفرع تحتاج معلومات موثّقة."
            : "Photo analysis is limited to possible doors, stairs, and ramps. A branch rating needs verified information.",
            features, [], [], []);
    }

    public static BranchInsight Parse(ReadOnlySpan<byte> body)
    {
        BranchInsight? result;
        try { result = JsonSerializer.Deserialize<BranchInsight>(body, Json); }
        catch (JsonException) { throw new ResourceFailure(502, "AI_INVALID_OUTPUT", "The observation could not be read."); }
        if (result is null || string.IsNullOrWhiteSpace(result.Summary))
            throw new ResourceFailure(502, "AI_INVALID_OUTPUT", "The observation is incomplete.");
        var features = (result.Features ?? []).Where(f => f is not null && Keys.Contains(f.Key)
            && f.Status is "visible" or "notVisible" or "unclear").DistinctBy(f => f.Key).ToList();
        return result with { Score = result.Score is int score ? Math.Clamp(score, 0, 100) : null,
            Features = features, Strengths = result.Strengths ?? [], Concerns = result.Concerns ?? [], Tips = result.Tips ?? [] };
    }
}
