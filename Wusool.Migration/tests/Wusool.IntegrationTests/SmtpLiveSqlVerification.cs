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
using Wusool.Application.Profiles;
using Wusool.Domain.Profiles;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Profiles;
namespace Wusool.IntegrationTests;

public sealed class SmtpLiveSqlVerification
{
 [P0LiveSqlFact] public async Task Existing136TableSql_EmailConfigurationAndFailureBoundaries_NoWritesOrSends()
 {
  const string connection="Server=DESKTOP-D59CRII;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool.Email.ReadOnlyVerification";
  using var parent=new SqlAuthenticationWebFactory(connection,new EphemeralDataProtectionProvider());
  using var factory=parent.WithWebHostBuilder(b=>{
   b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{{"DatabaseArchitecture:Use136Compatibility","true"},{"AccountIntegration:Enabled","true"},{"UserRegistrationIntegration:Enabled","true"}}));
   b.ConfigureTestServices(s=>{s.RemoveAll<Consolidation136Settings>();s.AddSingleton(new Consolidation136Settings(true));foreach(var service in s.Where(d=>d.ServiceType==typeof(IHostedService)&&d.ImplementationType?.Namespace is "Wusool.Web.Tracking" or "Wusool.Web.Reporting" or "Wusool.Web.Automation").ToArray())s.Remove(service);});
  });
  using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();await db.Database.OpenConnectionAsync();await UserPortalFinalDatabase.Guard((Microsoft.Data.SqlClient.SqlConnection)db.Database.GetDbConnection(),"Wusool_Dev");
  Assert.True(db.Uses136Compatibility);Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer",db.Database.ProviderName);Assert.Empty(await db.Database.GetPendingMigrationsAsync());
  await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0),(SELECT COUNT(*) FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID('dbo.DeliveryOutbox') AND is_disabled=0 AND is_not_trusted=0),(SELECT COUNT(*) FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID('dbo.DeliveryOutbox') AND is_disabled=0 AND is_not_trusted=0)";await using var r=await cmd.ExecuteReaderAsync();Assert.True(await r.ReadAsync());Assert.Equal(136,r.GetInt32(0));Assert.Equal(2,r.GetInt32(1));Assert.Equal(1,r.GetInt32(2));}
  var users=await db.Users.CountAsync();var roles=await db.Roles.CountAsync();var registrations=await db.Set<UserRegistration>().CountAsync();var outbox=await db.DeliveryOutbox.CountAsync();var sender=scope.ServiceProvider.GetRequiredService<IRegistrationEmail>();
  // No real recipient or token is generated and no provider I/O occurs in this check.
  var failureBoundaries=false;if(!sender.IsConfigured){using var c=factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});await Wusool.Tests.AuthenticationWebFactory.RefreshCsrfAsync(c);
   foreach(var path in new[]{"/api/auth/forgot-password","/api/auth/resend-confirmation"})Assert.Equal(HttpStatusCode.ServiceUnavailable,(await c.PostAsJsonAsync(path,new{email="smtp-unconfigured-check@example.invalid"})).StatusCode);failureBoundaries=true;}
  Assert.Equal(users,await db.Users.CountAsync());Assert.Equal(roles,await db.Roles.CountAsync());Assert.Equal(registrations,await db.Set<UserRegistration>().CountAsync());Assert.Equal(outbox,await db.DeliveryOutbox.CountAsync());
  // Read only presence/validity. Never write host names, addresses, tokens or credentials.
  var realConfig=new ConfigurationBuilder().AddUserSecrets<Program>().AddEnvironmentVariables().Build();var missing=new[]{"Host","Port","Username","Password","From","PublicOrigin"}.Where(k=>string.IsNullOrWhiteSpace(realConfig["RegistrationEmail:"+k])).ToArray();
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;var folder=Path.Combine(root!.FullName,"artifacts/smtp-integration");Directory.CreateDirectory(folder);
  await File.WriteAllTextAsync(Path.Combine(folder,"live-sql.json"),JsonSerializer.Serialize(new{passed=true,database="Wusool_Dev",physicalTables=136,sqlServerEfCore=true,trustedOutboxForeignKeys=2,trustedOutboxCheck=true,users,roles,registrations,outbox,missingSmtpSettings=missing,realTransportConfigured=new SmtpEmailTransport(realConfig).IsConfigured,publicOriginValid=EmailPublicOrigin.Valid(realConfig),unconfiguredApiBoundaries=failureBoundaries,originalDatabaseWritten=false,schemaChanged=false,providerSendAttempted=false,inboxDeliveryVerified=false,utc=DateTimeOffset.UtcNow},new JsonSerializerOptions{WriteIndented=true}));
 }
}
