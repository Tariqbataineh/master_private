using Wusool.Web.AI;

namespace Wusool.UnitTests;

public sealed class VisionObservationDedupTests
{
    [Fact]
    public void RepeatedObservations_AreKeptOnce_InOriginalOrder()
    {
        const string json = """
        {"observations":[
          {"kind":"door","description":"Dark closed door."},
          {"kind":"obstacle","description":"A dispenser with a white label is mounted on the wall."},
          {"kind":"obstacle","description":"A dispenser  with a white label is mounted on the wall. "},
          {"kind":"obstacle","description":"a dispenser with a white label is mounted on the wall."},
          {"kind":"sign","description":"A dispenser with a white label is mounted on the wall."}
        ],"visibleText":"","limitations":""}
        """;
        var result = OllamaVision.Validate(json);
        Assert.Equal(3, result.Observations.Count);
        Assert.Equal(["door", "obstacle", "sign"], result.Observations.Select(o => o.Kind));
    }

    [Fact]
    public void DistinctObservations_AreUnchanged()
    {
        const string json = """{"observations":[{"kind":"door","description":"A"},{"kind":"ramp","description":"B"}],"visibleText":"x","limitations":"y"}""";
        var result = OllamaVision.Validate(json);
        Assert.Equal(2, result.Observations.Count);
        Assert.Equal("x", result.VisibleText);
    }
}
