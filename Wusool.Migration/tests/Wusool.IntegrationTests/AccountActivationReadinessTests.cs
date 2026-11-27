using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Authentication;
namespace Wusool.IntegrationTests;

// Account-free real SQL verification. No users, passwords, MFA secrets, role grants,
// fabricated principals, alternate database, or test persistence provider are created.
public sealed class AccountActivationReadinessTests
{
 [P0LiveSqlFact] public async Task UnapprovedActivationCannotBootstrapIdentityMfaOrAdminWrites()
 {
  const string connection="Server=DESKTOP-D59CRII;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool.AccountActivation.ReadOnlyVerification";
  using var parent=new SqlAuthenticationWebFactory(connection,new EphemeralDataProtectionProvider());
  using var factory=parent.WithWebHostBuilder(b=>{
   b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{{"DatabaseArchitecture:Use136Compatibility","true"},{"AccountIntegration:Enabled","true"}}));
   b.ConfigureTestServices(s=>{s.RemoveAll<Consolidation136Settings>();s.AddSingleton(new Consolidation136Settings(true));foreach(var service in s.Where(d=>d.ServiceType==typeof(IHostedService)&&d.ImplementationType?.Namespace is "Wusool.Web.Tracking" or "Wusool.Web.Reporting" or "Wusool.Web.Automation").ToArray())s.Remove(service);});
  });
  using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer",db.Database.ProviderName);Assert.True(db.Uses136Compatibility);await db.Database.OpenConnectionAsync();await UserPortalFinalDatabase.Guard((Microsoft.Data.SqlClient.SqlConnection)db.Database.GetDbConnection(),"Wusool_Dev");
  async Task<long[]> Counts()=>[await db.Users.LongCountAsync(),await db.Roles.LongCountAsync(),await db.UserRoles.LongCountAsync(),await db.PermissionDefinitions.LongCountAsync(),await db.RolePermissions.LongCountAsync(),await db.PrivilegedAccessRequests.LongCountAsync(),await db.AccountSessions.LongCountAsync(),await db.SecurityEvents.LongCountAsync(),await db.DeliveryOutbox.LongCountAsync()];var before=await Counts();
  using var client=factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
  // Real HTTP pipeline must reject anonymous enrollment, step-up, privilege grants
  // and business writes before model validation or mutation. No credentials submitted.
  var paths=new[]{"/api/auth/mfa/setup","/api/auth/mfa/confirm","/api/auth/admin-step-up","/api/admin/security/permissions","/api/admin/security/privileged-requests","/api/admin/maintenance/windows","/api/admin/rules"};
  foreach(var path in paths)Assert.Equal(HttpStatusCode.Unauthorized,(await client.PostAsJsonAsync(path,new{})).StatusCode);
  Assert.Equal(before,await Counts());Assert.Equal(24,(await db.Database.GetAppliedMigrationsAsync()).Count());Assert.Empty(await db.Database.GetPendingMigrationsAsync());await using var cmd=db.Database.GetDbConnection().CreateCommand();cmd.CommandText="SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0";Assert.Equal(136,Convert.ToInt32(await cmd.ExecuteScalarAsync()));
  var config=new ConfigurationBuilder().AddUserSecrets<Program>().AddEnvironmentVariables().Build();var missing=new[]{"Host","Port","Username","Password","From","PublicOrigin"}.Where(k=>string.IsNullOrWhiteSpace(config["RegistrationEmail:"+k])).ToArray();
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;var folder=Path.Combine(root!.FullName,"artifacts/account-activation");Directory.CreateDirectory(folder);
  await File.WriteAllTextAsync(Path.Combine(folder,"readiness.json"),JsonSerializer.Serialize(new{status="BLOCKED_PENDING_EXPLICIT_REAL_IDENTITY_APPROVAL",database="Wusool_Dev",physicalTables=136,migrations=24,sqlServerEfCore=true,users=before[0],roles=before[1],roleAssignments=before[2],permissionDefinitions=before[3],permissionGrants=before[4],privilegedRequests=before[5],sessions=before[6],anonymousMutationBoundaries=paths.Length,mutationBoundariesPassed=true,accountAndSecurityCountsUnchanged=true,missingSmtpSettings=missing,supportedAdminPermissions=AdminPermissions.Codes,approvedRealIdentitiesProvided=false,provisioningPerformed=false,credentialsCreated=false,mfaEnrolled=false,positiveRealLoginVerified=false,positiveLiveAdminWorkflowVerified=false,schemaChanged=false,secondaryDatabaseUsed=false,mockPersistenceUsed=false,utc=DateTimeOffset.UtcNow},new JsonSerializerOptions{WriteIndented=true}));
 }
}
