using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Communication;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class AdminProviderIndependentTests
{
 internal static async Task<(TestAccount Account,string Key,HttpClient Client)> Admin(ProfileSqliteFixture f,bool write=true)
 {var a=await f.Account("Admin");var key=await P0SecurityIntegrationTests.EnableMfa(f,a);await P0SecurityIntegrationTests.Grant(f,write?["admin.read","admin.write"]:["admin.read"]);var c=f.Client();await P0SecurityIntegrationTests.LoginMfa(c,a,key);return(a,key,c);}
 internal static async Task<HttpResponseMessage> Send(HttpClient c,HttpMethod method,string path,object body,Guid? version=null,Guid? command=null)
 {using var r=new HttpRequestMessage(method,path){Content=JsonContent.Create(body)};if(version!=null)r.Headers.TryAddWithoutValidation("If-Match",'"'+version.Value.ToString("N")+'"');if(command!=null)r.Headers.Add("Idempotency-Key",command.ToString());return await c.SendAsync(r);}
 [Fact] public async Task MaintenanceWindows_OverlapConcurrencyHistoryAndAllPortalRoutesAreEnforced()
 {
  using var f=new ProfileSqliteFixture(accounts:true);var admin=await Admin(f);using var c=admin.Client;var user=await f.Account();using var client=f.Client();await LoginAsync(client,user);await RefreshCsrfAsync(client);var start=DateTimeOffset.UtcNow.AddHours(-1);var end=start.AddHours(2);var id=Guid.NewGuid();
  object Body(bool enabled,string scope="user")=>new{scope,startsAt=start,endsAt=end,enabled,message="Actual isolated maintenance",reason="Explicit isolated test window"};
  c.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");Assert.Equal(HttpStatusCode.BadRequest,(await Send(c,HttpMethod.Post,"/api/admin/maintenance/windows",Body(true),command:id)).StatusCode);await RefreshCsrfAsync(c);
  var created=await Send(c,HttpMethod.Post,"/api/admin/maintenance/windows",Body(true),command:id);Assert.Equal(HttpStatusCode.OK,created.StatusCode);var row=await created.Content.ReadFromJsonAsync<JsonElement>();var version=row.GetProperty("version").GetGuid();Assert.Equal(HttpStatusCode.OK,(await Send(c,HttpMethod.Post,"/api/admin/maintenance/windows",Body(true),command:id)).StatusCode);
  Assert.Equal(HttpStatusCode.Conflict,(await Send(c,HttpMethod.Post,"/api/admin/maintenance/windows",Body(true),command:Guid.NewGuid())).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await Send(c,HttpMethod.Post,"/api/admin/maintenance/windows",Body(true,"admin"),command:Guid.NewGuid())).StatusCode);
  foreach(var path in new[]{"/user/html/my-tickets.html","/user/actions/bookings","/api/bookings"})Assert.Equal(HttpStatusCode.ServiceUnavailable,(await client.GetAsync(path)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/auth/me")).StatusCode);
  // Stop remains reachable and still enforces real session lookup / CSRF / owner scope.
  Assert.NotEqual(HttpStatusCode.ServiceUnavailable,(await Send(client,HttpMethod.Post,"/user/actions/outdoor/"+Guid.NewGuid()+"/end",new{arrived=false,bookingVersion=Guid.NewGuid(),bookingRevision=1},Guid.NewGuid())).StatusCode);
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await Send(c,HttpMethod.Put,"/api/admin/maintenance/windows/"+id,Body(false),Guid.NewGuid())).StatusCode);Assert.Equal(HttpStatusCode.OK,(await Send(c,HttpMethod.Put,"/api/admin/maintenance/windows/"+id,Body(false),version)).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/user/html/my-tickets.html")).StatusCode);using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Single(await db.Set<MaintenanceWindow>().ToListAsync());Assert.Equal(2,await db.Set<AuditEvent>().CountAsync(a=>a.ResourceType=="maintenance-window"));
 }
 [Fact] public async Task Analytics_AggregateActualRecordsWithBoundedQueriesAndRecordedUtcDays()
 {
  using var f=new ProfileSqliteFixture(accounts:true);var admin=await Admin(f);using var c=admin.Client;var ids=await UserPortalSqlIntegrationTests.Catalog(f);using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();for(var i=0;i<200;i++)db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=admin.Account.Id,Action="controlled-recorded-event",ResourceType="fixture",ResourceId=ids.branch.ToString(),OccurredAt=DateTimeOffset.UtcNow.AddDays(-1)});await db.SaveChangesAsync();}
  f.Queries.Reset();var r=await c.GetAsync("/api/admin/analytics/operations?days=7");Assert.Equal(HttpStatusCode.OK,r.StatusCode);var data=await r.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(7,data.GetProperty("daily").GetArrayLength());Assert.True(data.GetProperty("daily").EnumerateArray().Sum(x=>x.GetProperty("auditEvents").GetInt64())>=200);Assert.Equal(1,data.GetProperty("branches").EnumerateArray().Sum(x=>x.GetProperty("count").GetInt32()));Assert.InRange(f.Queries.Commands.Count,9,28);Assert.DoesNotContain(string.Join('\n',f.Queries.Commands),"PasswordHash");Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync("/api/admin/analytics/operations?days=8")).StatusCode);
 }
 [Fact] public async Task FineGrainedReadOnlyAdmin_WrongRolesAndCsrfCannotPerformNewWrites()
 {
  using var f=new ProfileSqliteFixture(accounts:true);var admin=await Admin(f,write:false);using var c=admin.Client;Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/api/admin/analytics/operations")).StatusCode);var body=new{scope="user",startsAt=DateTimeOffset.UtcNow,endsAt=DateTimeOffset.UtcNow.AddHours(1),enabled=false,message="Not saved",reason="Denied test"};Assert.Equal(HttpStatusCode.Forbidden,(await Send(c,HttpMethod.Post,"/api/admin/maintenance/windows",body,command:Guid.NewGuid())).StatusCode);
  var unenrolled=await f.Account("Admin");using var unproven=f.Client();await LoginAsync(unproven,unenrolled,"Admin");Assert.Equal(HttpStatusCode.Forbidden,(await unproven.GetAsync("/api/admin/analytics/operations")).StatusCode);
  var user=await f.Account();using var other=f.Client();await LoginAsync(other,user);Assert.Equal(HttpStatusCode.Forbidden,(await other.GetAsync("/api/admin/analytics/operations")).StatusCode);using var anon=f.Client();Assert.Equal(HttpStatusCode.Unauthorized,(await anon.GetAsync("/api/admin/analytics/operations")).StatusCode);
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Empty(await db.Set<MaintenanceWindow>().ToListAsync());
 }
}
