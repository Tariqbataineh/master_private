using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Communication;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;

// Isolated regression coverage, never evidence of live SQL/Gmail/browser acceptance.
public sealed class SupportLifecycleTests
{
 [Theory][InlineData("/user/html/support-request")][InlineData("/user/html/support-request.html")][InlineData("/user/html/my-tickets.html")][InlineData("/user/html/my-tickets.html?support=7ac043a1-5d5f-4ac3-8d2d-7322e0d086ab")]
 public void SupportLoginReturn_KeepsTheIntendedOwnedPage(string value)=>Assert.Equal(value,Wusool.Web.Configuration.PublicContinuation.Destination(value));
 [Theory][InlineData("//example.invalid/user/html/my-tickets.html")][InlineData("/user/html/my-tickets.html?support=not-a-guid")][InlineData("/user/html/support-request?redirect=https://example.invalid")]
 public void SupportLoginReturn_RejectsExternalAndUnvalidatedSelectors(string value)=>Assert.NotEqual(value,Wusool.Web.Configuration.PublicContinuation.Destination(value));
 static string Tag(Guid version)=>'"'+version.ToString("N")+'"';
 static async Task<HttpResponseMessage> Send(HttpClient c,string path,HttpMethod method,object body,Guid version,Guid? command=null){using var r=new HttpRequestMessage(method,path){Content=JsonContent.Create(body)};r.Headers.TryAddWithoutValidation("If-Match",Tag(version));if(command!=null)r.Headers.Add("Idempotency-Key",command.Value.ToString("D"));return await c.SendAsync(r);}
 [Fact] public async Task UserAdminUser_PreservesPrivacy_Versions_Idempotency_History_AndNotifications(){
  using var f=new ProfileSqliteFixture();var user=await f.Account();var other=await f.Account();var admin=await f.Account("Admin");var key=await P0SecurityIntegrationTests.EnableMfa(f,admin);await P0SecurityIntegrationTests.Grant(f,"admin.read","admin.write");
  using var c=f.Client();await LoginAsync(c,user);c.DefaultRequestHeaders.Add("Idempotency-Key",Guid.NewGuid().ToString("D"));var create=new{subject="Isolated lifecycle",description="Fixture request only"};
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/api/users/me/support-requests",create)).StatusCode);await RefreshCsrfAsync(c);
  var created=await c.PostAsJsonAsync("/api/users/me/support-requests",create);Assert.Equal(HttpStatusCode.Created,created.StatusCode);var data=await created.Content.ReadFromJsonAsync<JsonElement>();var id=data.GetProperty("id").GetGuid();var initial=data.GetProperty("version").GetGuid();var path="/api/users/me/support-requests/"+id+"/messages";
  Assert.Contains("support-inbox",await c.GetStringAsync("/user/html/my-tickets.html"));Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/migration/support/tickets.js")).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync(path+"?requesterId="+other.Id)).StatusCode);
  using var noCsrf=f.Client();await LoginAsync(noCsrf,user);Assert.Equal(HttpStatusCode.BadRequest,(await Send(noCsrf,path,HttpMethod.Post,new{body="Missing CSRF"},initial,Guid.NewGuid())).StatusCode);
  Assert.Equal(HttpStatusCode.Created,(await c.PostAsJsonAsync("/api/users/me/support-requests",create)).StatusCode);
  using var outsider=f.Client();await LoginAsync(outsider,other);await RefreshCsrfAsync(outsider);
  Assert.Equal(HttpStatusCode.NotFound,(await outsider.GetAsync(path)).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await Send(outsider,path,HttpMethod.Post,new{body="Not my case"},initial,Guid.NewGuid())).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/api/admin/support-requests")).StatusCode);
  using var a=f.Client();await P0SecurityIntegrationTests.LoginMfa(a,admin,key);await RefreshCsrfAsync(a);
  var adminPath="/api/admin/support-requests/"+id;
  var note=await Send(a,adminPath+"/messages",HttpMethod.Post,new{body="PRIVATE INTERNAL NOTE",@internal=true},initial,Guid.NewGuid());Assert.Equal(HttpStatusCode.OK,note.StatusCode);var v=(await note.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("version").GetGuid();
  var reply=await Send(a,adminPath+"/messages",HttpMethod.Post,new{body="Public Admin reply",@internal=false},v,Guid.NewGuid());Assert.Equal(HttpStatusCode.OK,reply.StatusCode);v=(await reply.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("version").GetGuid();
  var threadText=await c.GetStringAsync(path);Assert.DoesNotContain("PRIVATE INTERNAL NOTE",threadText);using(var doc=JsonDocument.Parse(threadText))Assert.Single(doc.RootElement.GetProperty("items").EnumerateArray());
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await Send(c,path,HttpMethod.Post,new{body="Stale"},initial,Guid.NewGuid())).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await Send(c,path,HttpMethod.Post,new{body="Injected",@internal=true},v,Guid.NewGuid())).StatusCode);
  var resolve=await Send(a,adminPath,HttpMethod.Patch,new{status="Resolved",reason="Fixture resolution"},v);Assert.Equal(HttpStatusCode.OK,resolve.StatusCode);v=(await resolve.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("version").GetGuid();
  var command=Guid.NewGuid();var follow=await Send(c,path,HttpMethod.Post,new{body="Still needs assistance"},v,command);Assert.Equal(HttpStatusCode.OK,follow.StatusCode);var followData=await follow.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal("Open",followData.GetProperty("status").GetString());var current=followData.GetProperty("version").GetGuid();
  Assert.Equal(HttpStatusCode.OK,(await Send(c,path,HttpMethod.Post,new{body="Still needs assistance"},v,command)).StatusCode);
  Assert.Equal(HttpStatusCode.Conflict,(await Send(c,path,HttpMethod.Post,new{body="Changed retry"},v,command)).StatusCode);
  var close=await Send(a,adminPath,HttpMethod.Patch,new{status="Closed",reason="Fixture closure"},current);Assert.Equal(HttpStatusCode.OK,close.StatusCode);v=(await close.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("version").GetGuid();
  Assert.Equal(HttpStatusCode.Conflict,(await Send(c,path,HttpMethod.Post,new{body="Closed follow-up"},v,Guid.NewGuid())).StatusCode);
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(3,await db.Set<SupportMessage>().CountAsync(m=>m.RequestId==id));Assert.Equal(4,await db.Set<SupportCaseEvent>().CountAsync(e=>e.RequestId==id));Assert.Equal(2,await db.Set<AdminNotification>().CountAsync());Assert.Equal(3,await db.Set<UserNotification>().CountAsync());Assert.True(await db.Set<AuditEvent>().AnyAsync(e=>e.Action=="support-user-follow-up"&&e.ResourceId==id.ToString()));
 }
}
