using Wusool.Web.Configuration;

namespace Wusool.IntegrationTests;

public sealed class VisitorNavigationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://evil.example/user/html/account-settings.html")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("/user/html/../html/account-settings.html")]
    [InlineData("/user/html/%61ccount-settings.html")]
    [InlineData("%2Fuser%2Fhtml%2Faccount-settings.html")]
    [InlineData("/user/html/user-dashboard.html")]
    [InlineData("/visitor/html/login.html")]
    [InlineData("/user/html/account-settings.html#fragment")]
    [InlineData("/user/html/account-settings.html?x=%0d%0aLocation:evil")]
    [InlineData("/user/html/account-settings.html?x=%255c")]
    [InlineData("/user/html/account-settings.html?x=%5c")]
    [InlineData("/user/html/account-settings.html?x=%ZZ")]
    [InlineData("/user/html/account-settings.html?x=%")]
    [InlineData("/user/html/account-settings.html?x=%FF")]
    [InlineData(" /user/html/account-settings.html")]
    public void UnsupportedOrUnsafeDestination_UsesOnlyApprovedFallback(string? input) =>
        Assert.Equal(VisitorLoginIntegration.DashboardDestination, VisitorLoginIntegration.Destination(input));

    [Theory]
    [InlineData("/user/html/account-settings.html")]
    [InlineData("/user/html/account-settings.html?language=ar&tab=appearance")]
    [InlineData("/user/html/account-settings.html?label=hello%20world")]
    [InlineData("/user/html/account-settings.html?role=Admin&userId=forged")]
    public void SafeQuery_IsPreservedWithoutAuthorizationMeaning(string input) =>
        Assert.Equal(input,VisitorLoginIntegration.Destination(input));
}
