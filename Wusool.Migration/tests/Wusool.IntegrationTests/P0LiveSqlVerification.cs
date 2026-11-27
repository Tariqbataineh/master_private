using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Wusool.Application.Profiles;
using Wusool.Infrastructure.Persistence;

namespace Wusool.IntegrationTests;

public sealed class P0LiveSqlFactAttribute:FactAttribute
{public P0LiveSqlFactAttribute(){if(Environment.GetEnvironmentVariable("WUSOOL_P0_SQL_READONLY")!="DESKTOP-D59CRII/Wusool_Dev")Skip="Explicit existing-database read-only verification gate required. No provisioning is provided.";}}

public sealed class P0LiveSqlVerification
{
 [P0LiveSqlFact] public async Task Existing136TableDatabase_UsesRealEfIdentityAndFailsClosedWithoutProvisioning()
 {
  const string connection="Server=DESKTOP-D59CRII;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool.P0.ReadOnlyVerification";
  using var parent=new SqlAuthenticationWebFactory(connection,new EphemeralDataProtectionProvider());
  using var factory=parent.WithWebHostBuilder(b=>{
   b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{["DatabaseArchitecture:Use136Compatibility"]="true",["AccountIntegration:Enabled"]="true",["Stripe:Enabled"]="false",["PisPaymentGateway:Enabled"]="false"}));
   // Prevent unrelated retention/report/automation workers from writing during a read-only audit.
   b.ConfigureTestServices(s=>{s.RemoveAll<Consolidation136Settings>();s.AddSingleton(new Consolidation136Settings(true));foreach(var d in s.Where(d=>d.ServiceType==typeof(IHostedService)&&d.ImplementationType?.Namespace is "Wusool.Web.Tracking" or "Wusool.Web.Reporting" or "Wusool.Web.Automation").ToArray())s.Remove(d);});
  });
  using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
  Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer",db.Database.ProviderName);Assert.True(db.Uses136Compatibility);Assert.False(db.ChangeTracker.LazyLoadingEnabled);
  Assert.Equal(24,(await db.Database.GetAppliedMigrationsAsync()).Count());Assert.Empty(await db.Database.GetPendingMigrationsAsync());
  await db.Database.OpenConnectionAsync();await using(var cmd=db.Database.GetDbConnection().CreateCommand())
  {cmd.CommandText="SELECT CASE WHEN DB_NAME()='Wusool_Dev' AND CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'))='DESKTOP-D59CRII' AND SERVERPROPERTY('InstanceName') IS NULL AND (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)=136 THEN 1 ELSE 0 END";Assert.Equal(1,Convert.ToInt32(await cmd.ExecuteScalarAsync()));}
  var users=await db.Users.CountAsync();var roles=await db.Roles.CountAsync();var assignments=await db.UserRoles.CountAsync();var permissions=await db.PermissionDefinitions.CountAsync();var grants=await db.RolePermissions.CountAsync();var requests=await db.PrivilegedAccessRequests.CountAsync();var sessions=await db.AccountSessions.CountAsync();
  // No credentials are read and no synthetic principal is issued if there are no users.
  var smtp=scope.ServiceProvider.GetRequiredService<IAccountEmail>().IsConfigured;
  using var c=factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
  foreach(var path in new[]{"/api/auth/me","/api/auth/security-context","/api/admin/accounts","/api/admin/security/permissions","/api/admin/security/privileged-requests"})Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync(path)).StatusCode);
  foreach(var path in new[]{"/visitor/html/login.html","/org/html/organization-login.html","/admin/html/admin-login.html","/account/forgot-password","/account/reset-password"}){var response=await c.GetAsync(path);Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Contains("/migration/accounts/",await response.Content.ReadAsStringAsync());}
  // A forged state-changing request is rejected before the action, with no security writes.
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/auth/reset-password",new{userId="untrusted",token="invalid",newPassword="not-used",confirmPassword="not-used"})).StatusCode);
  Assert.Equal(users,await db.Users.CountAsync());Assert.Equal(roles,await db.Roles.CountAsync());Assert.Equal(grants,await db.RolePermissions.CountAsync());Assert.Equal(sessions,await db.AccountSessions.CountAsync());Assert.Equal(requests,await db.PrivilegedAccessRequests.CountAsync());
  await File.WriteAllTextAsync(Path.Combine(FindRoot(),"artifacts/p0-security/live-sql.json"),JsonSerializer.Serialize(new{database="Wusool_Dev",physicalTables=136,migrations=24,users,roles,assignments,permissions,grants,requests,sessions,smtpConfigured=smtp,sqlProvider=true,efIdentityStore=scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.IUserStore<Microsoft.AspNetCore.Identity.IdentityUser>>().GetType().FullName,anonymousBoundariesVerified=true,frontendAuthRecoveryRoutesVerified=true,positiveAuthenticationVerified=false,blocker=users==0?"No approved real accounts, roles or permission grants exist; no test identities were created.":"Owner interactive credentials are required; none were read or generated.",schemaChanged=false,originalAccountDataChanged=false,utc=DateTimeOffset.UtcNow},new JsonSerializerOptions{WriteIndented=true}));
 }
 static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null&&!File.Exists(Path.Combine(d.FullName,"Wusool.slnx")))d=d.Parent;return d!.FullName;}
}
