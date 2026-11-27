using Wusool.Application.Catalog;
using Wusool.Infrastructure.Payments;
namespace Wusool.UnitTests;

public sealed class BranchAddOnQuoteTests
{
    static readonly DateTimeOffset Start = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FullTermRemainingChargesTheFullBranchPrice() =>
        Assert.Equal(75m, BranchAddOns.ProratedUnit(75m, 30, 30));

    [Theory]
    [InlineData(75, 30, 15, 37.50)]   // half a monthly term
    [InlineData(75, 30, 10, 25.00)]
    [InlineData(75, 31, 10, 24.20)]   // 24.1935… rounds up to the next 0.01 JOD
    [InlineData(810, 365, 100, 221.92)] // 221.917… rounds up
    [InlineData(75, 30, 1, 2.50)]
    public void ProratesByRemainingDaysAndRoundsUp(decimal termUnit, int termDays, int remaining, decimal expected) =>
        Assert.Equal(expected, BranchAddOns.ProratedUnit(termUnit, termDays, remaining));

    [Fact]
    public void NeverChargesLessThanTheMinimum() =>
        Assert.Equal(BranchAddOns.MinimumUnit, BranchAddOns.ProratedUnit(10m, 365, 1));

    [Theory]
    [InlineData(75, 30, 0)]
    [InlineData(75, 30, 31)]
    [InlineData(0, 30, 10)]
    [InlineData(75, 0, 0)]
    public void RejectsInvalidTerms(decimal termUnit, int termDays, int remaining) =>
        Assert.Throws<ResourceFailure>(() => BranchAddOns.ProratedUnit(termUnit, termDays, remaining));

    [Fact]
    public void CountsAStartedDayAsRemainingAndCapsAtTheTerm()
    {
        var end = Start.AddMonths(1); // 30 days in November
        Assert.Equal(30, BranchAddOns.TermDays(Start, end));
        Assert.Equal(30, BranchAddOns.RemainingDays(Start, end, Start));
        Assert.Equal(30, BranchAddOns.RemainingDays(Start, end, Start.AddMinutes(-5)));
        Assert.Equal(15, BranchAddOns.RemainingDays(Start, end, Start.AddDays(15)));
        Assert.Equal(1, BranchAddOns.RemainingDays(Start, end, end.AddHours(-1)));
        Assert.Equal(0, BranchAddOns.RemainingDays(Start, end, end.AddHours(1)));
    }

    [Theory]
    [InlineData(1, "wusool-branches-starter")]
    [InlineData(2, "wusool-branches-business")]
    [InlineData(5, "wusool-branches-business")]
    [InlineData(6, "wusool-branches-enterprise")]
    [InlineData(100, "wusool-branches-enterprise")]
    public void UpgradesToTheTierForTheNewBranchTotal(int branches, string code) =>
        Assert.Equal(code, BranchAddOns.TierCode(branches));

    [Theory]
    [InlineData("STRIPE-ADDON-abc", true)]
    [InlineData("CLIQ-ADDON-abc", true)]
    [InlineData("STRIPE-SANDBOX-abc", false)]
    [InlineData("CLIQ-SANDBOX-abc", false)]
    [InlineData(null, false)]
    public void RecognisesAddOnInvoices(string? number, bool expected) =>
        Assert.Equal(expected, BranchAddOns.IsAddOn(number));
}
