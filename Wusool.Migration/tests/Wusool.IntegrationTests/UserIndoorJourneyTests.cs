using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Schema.Navigation;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class UserIndoorJourneyTests
{
 [Fact] public async Task ManualJourney_Persists_RequiresProofOwnershipCsrfAndEtag_NeverClaimsAiArrival()
 {
  using var f=new ProfileSqliteFixture();var ids=await UserPortalSqlIntegrationTests.Catalog(f);var account=await f.Account();var other=await f.Account();using var client=f.Client();await LoginAsync(client,account);await RefreshCsrfAsync(client);await AiBookingIntegrationTests.CheckedInFixture(f,client,account.Id,ids.org,ids.branch,ids.service);
  var from=Guid.NewGuid();var to=Guid.NewGuid();
  using(var scope=f.Factory.Services.CreateScope()){
   var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var map=new NavigationVersion{BranchId=ids.branch,Number=1,State="published",PublishedById=account.Id,PublishedAt=DateTimeOffset.UtcNow};var floor=new BranchFloor{BranchId=ids.branch,Key="ground",Name="Ground"};db.AddRange(map,floor,new NavigationNode{Id=from,NavigationVersionId=map.Id,FloorId=floor.Id,Key="a",Label="Reviewed start"},new NavigationNode{Id=to,NavigationVersionId=map.Id,FloorId=floor.Id,Key="b",Label="Reviewed destination"},new NavigationEdge{NavigationVersionId=map.Id,FromNodeId=from,ToNodeId=to,Accessible=true,Instruction="Authored fixture instruction"});await db.SaveChangesAsync();
  }
  var command=new{branchId=ids.branch,from,to};
  Assert.Equal(HttpStatusCode.PreconditionRequired,(await client.PostAsJsonAsync("/api/users/me/indoor-journeys",command)).StatusCode);
  var proof=await(await client.PostAsJsonAsync($"/api/branches/{ids.branch}/indoor/confirm-start",new{nodeId=from,confirmed=true})).Content.ReadFromJsonAsync<JsonElement>();client.DefaultRequestHeaders.Add("X-Wusool-Start-Proof",proof.GetProperty("startProof").GetString());
  var created=await client.PostAsJsonAsync("/api/users/me/indoor-journeys",command);Assert.Equal(HttpStatusCode.Created,created.StatusCode);var row=await created.Content.ReadFromJsonAsync<JsonElement>();var id=row.GetProperty("id").GetGuid();var path=$"/api/users/me/indoor-journeys/{id}";
  f.Queries.Reset();var loaded=await client.GetFromJsonAsync<JsonElement>(path);Assert.Equal(1,f.Queries.Commands.Count(q=>q.Contains("FROM \"NavigationNodes\"",StringComparison.Ordinal)));Assert.Equal(2,loaded.GetProperty("steps").GetArrayLength());Assert.False(loaded.GetProperty("aiVerified").GetBoolean());
  using var outsider=f.Client();await LoginAsync(outsider,other);Assert.Equal(HttpStatusCode.Forbidden,(await outsider.GetAsync(path)).StatusCode);
  using var noCsrf=f.Client();await LoginAsync(noCsrf,account);Assert.Equal(HttpStatusCode.BadRequest,(await noCsrf.PostAsJsonAsync(path+"/confirm-step",new{position=1,confirmed=true})).StatusCode);
  Assert.Equal(HttpStatusCode.PreconditionRequired,(await client.PostAsJsonAsync(path+"/confirm-step",new{position=1,confirmed=true})).StatusCode);
  client.DefaultRequestHeaders.TryAddWithoutValidation("If-Match","\""+loaded.GetProperty("version").GetGuid().ToString("N")+"\"");
  Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync(path+"/confirm-step",new{position=2,confirmed=true})).StatusCode);
  Assert.Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync(path+"/confirm-step",new{position=1,confirmed=true})).StatusCode);
  Assert.Equal(HttpStatusCode.PreconditionFailed,(await client.PostAsJsonAsync(path+"/confirm-step",new{position=1,confirmed=true})).StatusCode);
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal("user-reported-complete",(await db.NavigationJourneys.SingleAsync()).State);Assert.Equal(2,await db.NavigationJourneySteps.CountAsync(s=>s.State=="user-confirmed"));}
  var history=await client.GetFromJsonAsync<JsonElement>("/api/users/me/indoor-journeys");Assert.Equal(1,history.GetProperty("total").GetInt32());Assert.Equal(1,history.GetProperty("completedTotal").GetInt32());Assert.Equal(0,(await outsider.GetFromJsonAsync<JsonElement>("/api/users/me/indoor-journeys")).GetProperty("completedTotal").GetInt32());
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var edge=await db.Set<NavigationEdge>().SingleAsync();edge.Accessible=false;await db.SaveChangesAsync();}Assert.Equal(HttpStatusCode.Conflict,(await client.GetAsync(path)).StatusCode);
  using var anonymous=f.Client();Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync(path)).StatusCode);using var admin=f.Client();await LoginAsync(admin,await f.Account("Admin"),"Admin");Assert.Equal(HttpStatusCode.Forbidden,(await admin.GetAsync(path)).StatusCode);
 }
}



