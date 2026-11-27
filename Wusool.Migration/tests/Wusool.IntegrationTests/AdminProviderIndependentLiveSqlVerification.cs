using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Communication;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Controllers.Api;
namespace Wusool.IntegrationTests;
public sealed class AdminProviderIndependentLiveSqlVerification
{
 [P0LiveSqlFact] public async Task ActualSqlQueriesAndAnonymousBoundaries_NoProvisioningOrWrites()
 {
  const string connection="Server=DESKTOP-D59CRII;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool.AdminIndependent.ReadOnlyVerification";
  using var parent=new SqlAuthenticationWebFactory(connection,new EphemeralDataProtectionProvider());using var factory=parent.WithWebHostBuilder(b=>{
   b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{{"DatabaseArchitecture:Use136Compatibility","true"},{"AccountIntegration:Enabled","true"}}));
   b.ConfigureTestServices(s=>{s.RemoveAll<Consolidation136Settings>();s.AddSingleton(new Consolidation136Settings(true));foreach(var service in s.Where(d=>d.ServiceType==typeof(IHostedService)&&d.ImplementationType?.Namespace is "Wusool.Web.Tracking" or "Wusool.Web.Reporting" or "Wusool.Web.Automation").ToArray())s.Remove(service);});
  });
  using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();await db.Database.OpenConnectionAsync();await UserPortalFinalDatabase.Guard((Microsoft.Data.SqlClient.SqlConnection)db.Database.GetDbConnection(),"Wusool_Dev");Assert.True(db.Uses136Compatibility);Assert.False(db.ChangeTracker.LazyLoadingEnabled);Assert.Empty(await db.Database.GetPendingMigrationsAsync());
  async Task<long[]> Counts()=>[await db.Users.LongCountAsync(),await db.Roles.LongCountAsync(),await db.Set<MaintenanceWindow>().LongCountAsync(),await db.DeliveryOutbox.LongCountAsync()];var before=await Counts();
  // Operator-authorized read-only query execution, NOT a fabricated authenticated Admin.
  // HTTP authorization is verified separately below; no ClaimsPrincipal is manufactured.
  var controller=new AdminOperationsController(db){ControllerContext=new ControllerContext{HttpContext=new DefaultHttpContext()}};var response=await controller.OperationalAnalytics(7,default);var result=Assert.IsType<OkObjectResult>(response);var data=JsonSerializer.SerializeToElement(result.Value);Assert.Equal(7,data.GetProperty("daily").GetArrayLength());Assert.IsType<OkObjectResult>(await controller.Maintenance(default));
  using var client=factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});foreach(var path in new[]{"/api/admin/analytics/operations","/api/admin/maintenance","/api/admin/rules","/api/admin/message-templates/in-app"})Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
  Assert.Equal(before,await Counts());await using var cmd=db.Database.GetDbConnection().CreateCommand();cmd.CommandText="SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0";Assert.Equal(136,Convert.ToInt32(await cmd.ExecuteScalarAsync()));
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;await File.WriteAllTextAsync(Path.Combine(root!.FullName,"compatibility/admin-provider-independent/live-sql.json"),JsonSerializer.Serialize(new{passed=true,database="Wusool_Dev",physicalTables=136,sqlServerEfCore=true,lazyLoading=false,actualSqlAnalyticsAndManagementReads=true,anonymousDenied=true,users=before[0],roles=before[1],writesPerformed=false,schemaChanged=false,authenticatedLiveAdminAcceptance=false,blocker="A legitimate provisioned Admin with confirmed email, enrolled MFA and explicit permissions is required for live write acceptance.",utc=DateTimeOffset.UtcNow},new JsonSerializerOptions{WriteIndented=true}));
 }
}
