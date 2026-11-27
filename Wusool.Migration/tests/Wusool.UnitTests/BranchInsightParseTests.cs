using System.Text;
using System.Text.Json;
using Wusool.Application.Catalog;
using Wusool.Web.AI;

namespace Wusool.UnitTests;

public sealed class BranchInsightParseTests
{
    static byte[] Reply(object content) => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { message = new { role = "assistant", content = JsonSerializer.Serialize(content) } }));

    [Fact]
    public void Keeps_valid_features_once_and_clamps_the_score()
    {
        var r = OllamaBranchInsight.Parse(Reply(new
        {
            score = 140,
            summary = "Step-free entrance with a ramp.",
            features = new object[]
            {
                new { key = "ramp", status = "visible", evidence = "ramp left of door" },
                new { key = "ramp", status = "unclear", evidence = "duplicate" },
                new { key = "pool", status = "visible", evidence = "unknown key" },
                new { key = "steps", status = "maybe", evidence = "bad status" },
            },
            strengths = new[] { "Ramp" }, concerns = Array.Empty<string>(), tips = new[] { "Use the left door" },
        }));
        Assert.Equal(100, r.Score);
        var only = Assert.Single(r.Features);
        Assert.Equal("ramp", only.Key);
        Assert.Equal("visible", only.Status);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"message\":{}}")]
    public void Rejects_unreadable_replies(string raw)
    {
        var e = Assert.Throws<ResourceFailure>(() => OllamaBranchInsight.Parse(Encoding.UTF8.GetBytes(raw)));
        Assert.Equal("AI_INVALID_OUTPUT", e.Code);
    }

    [Fact]
    public void Rejects_an_empty_summary()
    {
        var e = Assert.Throws<ResourceFailure>(() => OllamaBranchInsight.Parse(Reply(new { score = 50, summary = " ", features = Array.Empty<object>(), strengths = Array.Empty<string>(), concerns = Array.Empty<string>(), tips = Array.Empty<string>() })));
        Assert.Equal("AI_INVALID_OUTPUT", e.Code);
    }
}
