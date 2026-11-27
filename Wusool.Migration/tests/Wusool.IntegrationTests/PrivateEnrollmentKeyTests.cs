using Wusool.InitialAdmin;
namespace Wusool.IntegrationTests;
public sealed class PrivateEnrollmentKeyTests
{
 [Fact] public void AcceptsCanonicalIdentityKey()=>PrivateEnrollmentKey.Validate("JBSWY3DPEHPK3PXP");
 [Theory][InlineData("")][InlineData("not-a-key")][InlineData("ABC\u001b[2J")][InlineData("ABC\r\nDEF")]
 public void RejectsNonBase32AndTerminalInjection(string value)=>Assert.Throws<ArgumentException>(()=>PrivateEnrollmentKey.Validate(value));
}
