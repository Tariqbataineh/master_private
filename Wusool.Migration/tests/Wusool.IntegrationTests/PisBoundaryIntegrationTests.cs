using Microsoft.EntityFrameworkCore;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Schema.Billing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Infrastructure.Payments;
namespace Wusool.IntegrationTests;
public sealed class PisBoundaryIntegrationTests
{
 [Fact] public async Task ActualDi_DefaultSecurityProvider_FailsClosedEvenWhenFlagEnabled()
 {
  using var f=new ProfileSqliteFixture();using var scope=f.Factory.Services.CreateScope();var config=scope.ServiceProvider.GetRequiredService<IConfiguration>();config["PisPaymentGateway:Enabled"]="true";config["PisPaymentGateway:BaseUrl"]="https://pis.example.invalid/";
  Assert.IsType<UnconfiguredPisRequestSecurity>(scope.ServiceProvider.GetRequiredService<IPisRequestSecurity>());
  var client=scope.ServiceProvider.GetRequiredService<PisPaymentGatewayClient>();
  var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>client.InitiateAsync("{\"groupHeader\":{},\"instructionsInfo\":[{}]}","contract-test","interaction-test"));
  Assert.StartsWith("PIS_SECURITY_PROFILE_UNCONFIGURED",error.Message);var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(0,await db.Set<PaymentTransaction>().AsNoTracking().CountAsync());Assert.Equal(0,await db.Set<Wusool.Domain.Billing.Subscription>().AsNoTracking().CountAsync());
 }
 [Fact] public async Task LegacyCallerCannotBypassSecurityProfile()
 {
  using var f=new ProfileSqliteFixture();using var scope=f.Factory.Services.CreateScope();scope.ServiceProvider.GetRequiredService<IConfiguration>()["PisPaymentGateway:Enabled"]="true";scope.ServiceProvider.GetRequiredService<IConfiguration>()["PisPaymentGateway:BaseUrl"]="https://pis.example.invalid/";
  var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>scope.ServiceProvider.GetRequiredService<PisPaymentGatewayClient>().InitiatePaymentAsync("{}","contract-token","contract-key","contract-signature","command"));Assert.StartsWith("PIS_LEGACY_AUTH_UNSUPPORTED",error.Message);
 }
}
