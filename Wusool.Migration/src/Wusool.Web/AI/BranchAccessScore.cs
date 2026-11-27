namespace Wusool.Web.AI;

/// <summary>One accessibility feature as the organization reported it: availability, admin verification and a linked photo.</summary>
public sealed record ReportedFeature(string Code, string Name, bool? Available, bool Verified, bool HasPhoto = false);

/// <summary>Feature part of the branch score.</summary>
public sealed record FeatureScore(int? Score, int Available, int Unavailable, int Unknown, int Verified, int Unverified, int Total, int WithPhoto = 0);

/// <summary>
/// Organization-facing branch accessibility score. Combines the local AI's photo estimate with the features the
/// organization reported. Each known feature is worth the same number of points:
///   available with a linked photo = full points, available without a photo = 75 %, not available = 0.
/// Unknown features are left out (neither raise nor lower). Stairs carry no favourable direction and are excluded.
/// Reported features count before admin review but stay labelled unverified.
/// </summary>
public static class BranchAccessScore
{
    public static readonly string[] Neutral = ["stairs"];
    public const decimal WithoutPhotoCredit = 0.75m;

    public static decimal Credit(ReportedFeature f) => f.Available switch { true => f.HasPhoto ? 1m : WithoutPhotoCredit, _ => 0m };

    public static FeatureScore Features(IReadOnlyCollection<ReportedFeature> features)
    {
        var scored = features.Where(f => !Neutral.Contains(f.Code, StringComparer.OrdinalIgnoreCase)).ToArray();
        var known = scored.Where(f => f.Available != null).ToArray();
        var yes = known.Count(f => f.Available == true);
        int? score = known.Length == 0 ? null : (int)Math.Round(100m * known.Sum(Credit) / known.Length, MidpointRounding.AwayFromZero);
        return new(score, yes, known.Length - yes, scored.Length - known.Length, known.Count(f => f.Verified), known.Count(f => !f.Verified), scored.Length, known.Count(f => f.Available == true && f.HasPhoto));
    }

    /// <summary>Equal blend of the AI photo score and the feature score; either alone when the other is missing.</summary>
    public static int? Combine(int? aiScore, int? featureScore) => (aiScore, featureScore) switch
    {
        (int a, int f) => (int)Math.Round((Math.Clamp(a, 0, 100) + Math.Clamp(f, 0, 100)) / 2m, MidpointRounding.AwayFromZero),
        (int a, null) => Math.Clamp(a, 0, 100),
        (null, int f) => Math.Clamp(f, 0, 100),
        _ => null
    };

    public static string Band(int? score) => score switch
    {
        null => "not-analyzed",
        >= 80 => "excellent",
        >= 60 => "good",
        >= 40 => "fair",
        _ => "needs-work"
    };
}
