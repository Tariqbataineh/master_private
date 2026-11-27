using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Bookings;
using Wusool.Domain.Schema.Navigation;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class AiBookingIntegrationTests
{
 internal static readonly AsyncLocal<Func<ProfileSqliteFixture>?> FixtureFactory=new();
 internal static ProfileSqliteFixture NewFixture()=>FixtureFactory.Value?.Invoke()??new ProfileSqliteFixture();
 internal static async Task CheckedInFixture(ProfileSqliteFixture f,HttpClient client,string owner,Guid org,Guid branch,Guid service)
 {
  var staff=await f.Account("Organization");using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var now=DateTimeOffset.UtcNow;
  var booking=new Booking{Id=Guid.NewGuid(),UserId=owner,OrganizationId=org,BranchId=branch,ServiceId=service,CommandId=Guid.NewGuid(),RequestHash=new byte[32],Reference=Guid.NewGuid().ToString("N"),Status="in-progress",JourneyState="serving",Version=Guid.NewGuid(),DurationMinutes=30,StartsAt=now,EndsAt=now.AddMinutes(30),Time="09:00",Date=DateOnly.FromDateTime(now.DateTime),VerifiedById=staff.Id,VerifiedAt=now,PassUsedAt=now,ReceivedAt=now};db.Add(booking);await db.SaveChangesAsync();
  var response=await client.PostAsJsonAsync("/user/actions/navigation/lease",new{bookingId=booking.Id});Assert.Equal(HttpStatusCode.OK,response.StatusCode);client.DefaultRequestHeaders.Add("X-Wusool-Navigation-Lease",(await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lease").GetString());
 }
 [Fact] public async Task QrLease_Route_Stop_Rescan_Closure_EnforcesSqlStateWithoutOllama()
 {
  using var f=NewFixture();var ids=await UserPortalSqlIntegrationTests.Catalog(f);var user=await f.Account();var staff=await f.Account("Organization");using var c=f.Client();await LoginAsync(c,user);await RefreshCsrfAsync(c);
  using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
  var b=new Booking{Id=Guid.NewGuid(),UserId=user.Id,OrganizationId=ids.org,BranchId=ids.branch,ServiceId=ids.service,CommandId=Guid.NewGuid(),RequestHash=new byte[32],Reference=Guid.NewGuid().ToString("N"),DurationMinutes=30,StartsAt=DateTimeOffset.UtcNow,EndsAt=DateTimeOffset.UtcNow.AddMinutes(30),Status="confirmed",JourneyState="arrived",Version=Guid.NewGuid(),Time="09:00",Date=DateOnly.FromDateTime(DateTime.UtcNow)};db.Add(b);await db.SaveChangesAsync();
  async Task<HttpResponseMessage> Lease()=>await c.PostAsJsonAsync("/user/actions/navigation/lease",new{bookingId=b.Id});
  Assert.Equal(HttpStatusCode.Forbidden,(await Lease()).StatusCode);
  b.Status="in-progress";b.JourneyState="serving";b.VerifiedById=staff.Id;b.VerifiedAt=b.PassUsedAt=b.ReceivedAt=DateTimeOffset.UtcNow;await db.SaveChangesAsync();
  var lease=await Lease();Assert.Equal(HttpStatusCode.OK,lease.StatusCode);var token=(await lease.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lease").GetString();c.DefaultRequestHeaders.Add("X-Wusool-Navigation-Lease",token);
  var floor=new BranchFloor{BranchId=ids.branch,Key="test-only",Name="TEST ONLY"};db.Add(floor);var map=new NavigationVersion{BranchId=ids.branch,Number=1,State="published",PublishedById=staff.Id,PublishedAt=DateTimeOffset.UtcNow};db.Add(map);var start=new NavigationNode{NavigationVersionId=map.Id,FloorId=floor.Id,Key="entry",Label="TEST entry"};var end=new NavigationNode{NavigationVersionId=map.Id,FloorId=floor.Id,Key="end",Label="TEST destination"};db.AddRange(start,end);db.Add(new NavigationEdge{NavigationVersionId=map.Id,FromNodeId=start.Id,ToNodeId=end.Id,Instruction="Authored TEST connection",Accessible=true});await db.SaveChangesAsync();
  using(var foreign=f.Client()){var other=await f.Account();await LoginAsync(foreign,other);foreign.DefaultRequestHeaders.Add("X-Wusool-Navigation-Lease",token);Assert.Equal(HttpStatusCode.Forbidden,(await foreign.GetAsync($"/api/branches/{ids.branch}/indoor/landmarks")).StatusCode);}Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync($"/api/branches/{Guid.NewGuid()}/indoor/landmarks")).StatusCode);
  var unknown=await c.PostAsJsonAsync($"/api/users/me/branches/{ids.branch}/localize",new{});Assert.Equal(HttpStatusCode.OK,unknown.StatusCode);Assert.Equal("unknown-location",(await unknown.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("state").GetString());
  var proof=await c.PostAsJsonAsync($"/api/branches/{ids.branch}/indoor/confirm-start",new{nodeId=start.Id,confirmed=true});Assert.Equal(HttpStatusCode.OK,proof.StatusCode);c.DefaultRequestHeaders.Add("X-Wusool-Start-Proof",(await proof.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("startProof").GetString());
  async Task<JsonElement> Start(){var r=await c.PostAsJsonAsync("/api/users/me/indoor-journeys",new{branchId=ids.branch,from=start.Id,to=end.Id});Assert.Equal(HttpStatusCode.Created,r.StatusCode);return await r.Content.ReadFromJsonAsync<JsonElement>();}
  var journey=await Start();var jid=journey.GetProperty("id").GetGuid();var version=journey.GetProperty("version").GetGuid();Assert.Equal(b.Id,(await db.NavigationJourneys.AsNoTracking().SingleAsync(j=>j.Id==jid)).BookingId);
  Assert.Equal(HttpStatusCode.OK,(await AiNavigationIntegrationTests.Send(c,HttpMethod.Post,$"/api/users/me/indoor-journeys/{jid}/confirm-step",new{position=1,confirmed=true},version)).StatusCode);await db.Entry(b).ReloadAsync();Assert.Equal("in-progress",b.Status);
  var next=await Start();Assert.Equal(HttpStatusCode.OK,(await AiNavigationIntegrationTests.Send(c,HttpMethod.Post,$"/api/users/me/indoor-journeys/{next.GetProperty("id").GetGuid()}/stop",new{},next.GetProperty("version").GetGuid())).StatusCode);await db.Entry(b).ReloadAsync();Assert.Equal("in-progress",b.Status);
  b.Status="completed";b.CompletedAt=DateTimeOffset.UtcNow;await db.SaveChangesAsync();Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync($"/api/users/me/indoor-journeys/{jid}")).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await Lease()).StatusCode);
 }
 [Fact] public async Task Lease_RejectsOtherOwner_MissingCsrf_AndUnleasedLocalization()
 {
  using var f=NewFixture();var ids=await UserPortalSqlIntegrationTests.Catalog(f);var u=await f.Account();using var c=f.Client();await LoginAsync(c,u);
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/user/actions/navigation/lease",new{bookingId=Guid.NewGuid()})).StatusCode);await RefreshCsrfAsync(c);Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync("/user/actions/navigation/lease",new{bookingId=Guid.NewGuid()})).StatusCode);
  Assert.Equal(HttpStatusCode.Forbidden,(await c.PostAsJsonAsync($"/api/users/me/branches/{ids.branch}/localize",new{})).StatusCode);
  using var gateScope=f.Factory.Services.CreateScope();var gate=gateScope.ServiceProvider.GetRequiredService<Wusool.Web.AI.NavigationBookingGate>();var expired=gate.Issue(new(Guid.NewGuid(),ids.branch,u.Id,DateTimeOffset.UtcNow.AddSeconds(-1)));Assert.Null(gate.Read(expired,u.Id));Assert.Null(gate.Read(expired,"other-user"));
 }
 [Fact] public async Task ExistingRubric_ProvisionalReview_Publication_NoInventedFacilities()
 {
  using var f=NewFixture();var setup=await ManagementIntegrationTests.Setup(f);using var author=setup.admin;var reviewer=await f.Account("Admin");using var review=f.Client();await LoginAsync(review,reviewer,"Admin");await RefreshCsrfAsync(review);var ids=await UserPortalSqlIntegrationTests.Catalog(f);
  var ordinary=await f.Account();using var reader=f.Client();await LoginAsync(reader,ordinary);
  var policy=await AiNavigationIntegrationTests.Send(author,HttpMethod.Put,"/api/admin/ai/readiness-policy",new{criteria=new[]{new{key="services",category="Services",weight=1}}},create:true);Assert.Equal(HttpStatusCode.OK,policy.StatusCode);
  Assert.Equal(JsonValueKind.Null,(await reader.GetFromJsonAsync<JsonElement>($"/api/users/me/branches/{ids.branch}/readiness")).GetProperty("score").ValueKind);
  var r=await author.PostAsJsonAsync($"/api/branches/{ids.branch}/ai/assessment",new{});Assert.Equal(HttpStatusCode.OK,r.StatusCode);var a=await r.Content.ReadFromJsonAsync<JsonElement>();var url=$"/api/branches/{ids.branch}/ai/assessment/{a.GetProperty("id").GetGuid()}/publish";var version=a.GetProperty("version").GetGuid();
  Assert.Equal(HttpStatusCode.Forbidden,(await AiNavigationIntegrationTests.Send(author,HttpMethod.Post,url,new{reason="No self approval"},version)).StatusCode);Assert.Equal(HttpStatusCode.OK,(await AiNavigationIntegrationTests.Send(review,HttpMethod.Post,url,new{reason="Reviewed controlled existing-rubric evidence"},version)).StatusCode);Assert.Equal(HttpStatusCode.PreconditionFailed,(await AiNavigationIntegrationTests.Send(review,HttpMethod.Post,url,new{reason="Stale decision"},version)).StatusCode);
  Assert.Equal(JsonValueKind.Number,(await reader.GetFromJsonAsync<JsonElement>($"/api/users/me/branches/{ids.branch}/readiness")).GetProperty("score").ValueKind);
  using var changed=f.Factory.Services.CreateScope();var db=changed.ServiceProvider.GetRequiredService<WusoolDbContext>();var branch=await db.Set<Wusool.Domain.Catalog.Branch>().SingleAsync(b=>b.Id==ids.branch);branch.Name+=" changed evidence";await db.SaveChangesAsync();Assert.Equal(JsonValueKind.Null,(await reader.GetFromJsonAsync<JsonElement>($"/api/users/me/branches/{ids.branch}/readiness")).GetProperty("score").ValueKind);
 }
}
