using Wusool.Web.Authentication;

namespace Wusool.UnitTests;

public sealed class AuthenticationContextTests
{
    [Theory]
    [InlineData("User")]
    [InlineData("Admin")]
    public void SingleEstablishedRole_IsProjected(string role) => Assert.Equal(role, ServerAccountContext.ResolveRole([role]));

    [Theory]
    [InlineData()]
    [InlineData("Organization")]
    [InlineData("SuperAdmin")]
    [InlineData("user")]
    [InlineData("User", "Admin")]
    public void MissingAmbiguousOrUnsupportedContext_FailsClosed(params string[] roles) => Assert.Null(ServerAccountContext.ResolveRole(roles));
}
