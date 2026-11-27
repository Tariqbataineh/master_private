using Wusool.Web.AI;
namespace Wusool.UnitTests;

public sealed class BranchAccessScoreTests
{
    static ReportedFeature F(string code, bool? available, bool verified = false, bool photo = false) => new(code, code, available, verified, photo);

    [Fact]
    public void CountsUnverifiedReportedFeatures()
    {
        var s = BranchAccessScore.Features([F("entranceRamp", true, photo: true), F("elevator", true, verified: true, photo: true), F("accessibleParking", false), F("brailleSigns", false)]);
        Assert.Equal(50, s.Score);
        Assert.Equal(2, s.Available);
        Assert.Equal(2, s.Unavailable);
        Assert.Equal(1, s.Verified);
        Assert.Equal(3, s.Unverified);
    }

    [Fact]
    public void UnknownFeaturesAreNotPenalized()
    {
        var s = BranchAccessScore.Features([F("entranceRamp", true, photo: true), F("elevator", null), F("widePathways", null)]);
        Assert.Equal(100, s.Score);
        Assert.Equal(2, s.Unknown);
    }

    [Fact]
    public void StairsAreNeutral()
    {
        var s = BranchAccessScore.Features([F("stairs", true), F("entranceRamp", false)]);
        Assert.Equal(0, s.Score);
        Assert.Equal(1, s.Total);
    }

    [Fact]
    public void NoReportedFeaturesGivesNoScore() =>
        Assert.Null(BranchAccessScore.Features([F("entranceRamp", null), F("stairs", false)]).Score);

    [Theory]
    [InlineData(35, 17, 26)]
    [InlineData(80, null, 80)]
    [InlineData(null, 60, 60)]
    [InlineData(150, 50, 75)]
    public void CombinesPhotoAndFeatureScores(int? ai, int? features, int expected) =>
        Assert.Equal(expected, BranchAccessScore.Combine(ai, features));

    [Fact]
    public void NothingToCombineIsNull() => Assert.Null(BranchAccessScore.Combine(null, null));

    [Theory]
    [InlineData(null, "not-analyzed")]
    [InlineData(85, "excellent")]
    [InlineData(60, "good")]
    [InlineData(40, "fair")]
    [InlineData(26, "needs-work")]
    public void MapsScoresToBands(int? score, string band) => Assert.Equal(band, BranchAccessScore.Band(score));

    [Fact]
    public void PhotoBackedFeaturesEarnFullPointsOthersThreeQuarters()
    {
        Assert.Equal(100, BranchAccessScore.Features([F("entranceRamp", true, photo: true)]).Score);
        Assert.Equal(75, BranchAccessScore.Features([F("entranceRamp", true)]).Score);
        var mixed = BranchAccessScore.Features([F("entranceRamp", true, photo: true), F("elevator", true), F("accessibleParking", false)]);
        Assert.Equal(58, mixed.Score); // (1 + 0.75 + 0) / 3
        Assert.Equal(1, mixed.WithPhoto);
    }

    [Fact]
    public void UnavailableFeaturesLowerTheScore()
    {
        var before = BranchAccessScore.Features([F("entranceRamp", true, photo: true), F("elevator", true, photo: true)]).Score;
        var after = BranchAccessScore.Features([F("entranceRamp", true, photo: true), F("elevator", true, photo: true), F("brailleSigns", false)]).Score;
        Assert.True(after < before);
    }
}
