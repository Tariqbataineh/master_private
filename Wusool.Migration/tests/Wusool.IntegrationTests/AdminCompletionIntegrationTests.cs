using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Billing;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class AdminCompletionIntegrationTests
{
 static async Task<HttpResponseMessage> Write(HttpClient c,HttpMethod method,string path,object body,Guid? version=null,bool create=false){var r=new HttpRequestMessage(method,path){Content=JsonContent.Create(body)};if(version.HasValue)r.Headers.TryAddWithoutValidation("If-Match",'"'+version.Value.ToString("N")+'"');if(create)r.Headers.TryAddWithoutValidation("If-None-Match","*");return await c.SendAsync(r);}
 static async Task<Guid> Version(HttpResponseMessage r){Assert.Equal(HttpStatusCode.OK,r.StatusCode);return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("version").GetGuid();}
 static object Theme(string color)=>new{primaryColor=color,sidebarColor="#112233",backgroundColor="#FFFFFF",cardRadius=12};
 [Fact]public async Task Restore_UsesCurrentHead_AppendsPublicationAndAudit_WithoutRemovingHistory(){
  using var f=new ProfileSqliteFixture();var a=await f.AdminAccount();using var c=f.Client();await LoginAsync(c,a,"Admin");await RefreshCsrfAsync(c);
  var first=await Version(await Write(c,HttpMethod.Put,"/api/admin/ui/theme/publish",Theme("#123456"),create:true));using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var source=await db.Set<ConfigurationVersion>().AsNoTracking().SingleAsync();
  var second=await Version(await Write(c,HttpMethod.Put,"/api/admin/ui/theme/publish",Theme("#654321"),first));var path="/api/admin/configuration-history/"+source.Id+"/restore";
  Assert.Equal(HttpStatusCode.PreconditionRequired,(await Write(c,HttpMethod.Post,path,new{reason="Restore reviewed theme"})).StatusCode);
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await Write(c,HttpMethod.Post,path,new{reason="Stale head"},first)).StatusCode);
  await Version(await Write(c,HttpMethod.Post,path,new{reason="Restore reviewed theme"},second));
  Assert.Equal(3,await db.Set<ConfigurationVersion>().CountAsync());Assert.Equal("#123456",(await c.GetFromJsonAsync<JsonElement>("/api/admin/ui/theme")).GetProperty("data").GetProperty("primaryColor").GetString());Assert.True(await db.Set<Wusool.Domain.Communication.AuditEvent>().AnyAsync(e=>e.Action=="configuration-restore"&&e.Reason!.Contains(source.Id.ToString("D"))));
 }
 [Fact]public async Task Restore_RejectsDrafts_UnknownTypes_MassAssignment_CsrfAndNonAdmin(){
  using var f=new ProfileSqliteFixture();var a=await f.AdminAccount();var u=await f.Account();using var c=f.Client();using var user=f.Client();using var anon=f.Client();await LoginAsync(c,a,"Admin");await LoginAsync(user,u,"User");
  Assert.Equal(HttpStatusCode.BadRequest,(await Write(c,HttpMethod.Post,"/api/admin/configuration-history/"+Guid.NewGuid()+"/restore",new{reason="x"},Guid.NewGuid())).StatusCode);await RefreshCsrfAsync(c);
  var head=await Version(await Write(c,HttpMethod.Put,"/api/admin/ui/theme/draft",Theme("#123456"),create:true));using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var source=await db.Set<ConfigurationVersion>().SingleAsync();var path="/api/admin/configuration-history/"+source.Id+"/restore";
  Assert.Equal(HttpStatusCode.Conflict,(await Write(c,HttpMethod.Post,path,new{reason="Draft"},head)).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await Write(c,HttpMethod.Post,path,new{reason="x",role="Admin"},head)).StatusCode);
  await RefreshCsrfAsync(user);Assert.Equal(HttpStatusCode.Forbidden,(await Write(user,HttpMethod.Post,path,new{reason="x"},head)).StatusCode);Assert.Equal(HttpStatusCode.Unauthorized,(await anon.GetAsync("/api/admin/billing/invoices")).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await user.GetAsync("/api/admin/billing/invoices")).StatusCode);Assert.Single(await db.Set<ConfigurationVersion>().ToListAsync());
 }
 [Fact]public async Task Ledger_ReturnsOnlyRecordedValues_ExcludesProviderSecrets_AndAccountProjectionIsPrivate(){
  using var f=new ProfileSqliteFixture();var a=await f.AdminAccount();using var c=f.Client();await LoginAsync(c,a,"Admin");using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
  Assert.Equal(0,(await c.GetFromJsonAsync<JsonElement>("/api/admin/billing/invoices")).GetProperty("total").GetInt32());Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync("/api/admin/billing/invoices/"+Guid.NewGuid()+"/payments")).StatusCode);
  var accounts=await c.GetStringAsync("/api/admin/accounts");Assert.Contains("supportCount",accounts);Assert.Contains("reviewCount",accounts);Assert.DoesNotContain("passwordHash",accounts);Assert.DoesNotContain("securityStamp",accounts);Assert.DoesNotContain("professionalSummary",accounts);Assert.Equal(0,await db.Set<Invoice>().CountAsync());
 }
}
