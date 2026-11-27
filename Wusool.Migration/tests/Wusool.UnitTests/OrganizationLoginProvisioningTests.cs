using Wusool.Infrastructure.Profiles;
namespace Wusool.UnitTests;
public sealed class OrganizationLoginProvisioningTests
{
 [Theory]
 [InlineData("tariq@gmail.com",true)]
 [InlineData("info@orange.jo",true)]
 [InlineData("academy@wusool.test",false)]
 [InlineData("owner@example.invalid",false)]
 [InlineData("owner@localhost",false)]
 [InlineData("tariq @gmail.com",false)]
 [InlineData("first@example.org,second@example.org",false)]
 [InlineData(null,false)]
 public void ReservedAndMalformedMailboxesNeverReceiveActivation(string? address,bool expected)=>Assert.Equal(expected,OrganizationLoginProvisioning.Deliverable(address));
}
