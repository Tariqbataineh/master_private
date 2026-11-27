using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class UserAccessNeedsTests
{
 [Fact]public async Task Preferences_AreSelfOwned_StrictVersioned_AndOnlyReviewedFeaturesMatch()
 {
  using var f=new ProfileSqliteFixture();var owner=await f.Account();var other=await f.Account();var catalog=await UserPortalSqlIntegrationTests.Catalog(f);using var c=f.Client();await LoginAsync(c,owner);await RefreshCsrfAsync(c);
  var initial=await c.GetFromJsonAsync<JsonElement>("/api/users/me/access-needs");Assert.False(initial.GetProperty("exists").GetBoolean());
  var input=new{accessibilityNeeds=new[]{"staff-assistance"},routePreferences=new[]{"prefer-elevator"},guidanceMethod="both"};
  Assert.Equal(HttpStatusCode.PreconditionRequired,(await c.PutAsJsonAsync("/api/users/me/access-needs",input)).StatusCode);
  using var create=new HttpRequestMessage(HttpMethod.Put,"/api/users/me/access-needs"){Content=JsonContent.Create(input)};create.Headers.IfNoneMatch.ParseAdd("*");var saved=await c.SendAsync(create);Assert.Equal(HttpStatusCode.OK,saved.StatusCode);var tag=saved.Headers.ETag!.Tag;
  var unknown=await c.GetFromJsonAsync<JsonElement>("/api/users/me/recommendations");Assert.Equal(2,unknown.GetProperty("items")[0].GetProperty("unknown").GetInt32());Assert.Equal(JsonValueKind.Null,unknown.GetProperty("items")[0].GetProperty("matchPercentage").ValueKind);
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();foreach(var code in new[]{"staffAssistance","elevator"}){var feature=new AccessibilityFeature{Code=code,Name=code};db.Add(feature);db.Add(new BranchFacility{BranchId=catalog.branch,FeatureId=feature.Id,Available=true,VerifiedAt=DateTimeOffset.UtcNow,VerifiedById=owner.Id});}db.Add(new BranchAccessibilityAssessment{BranchId=catalog.branch,Source="TEST-only",Score=72,VerifiedById=owner.Id,VerifiedAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync();}
  var matched=await c.GetFromJsonAsync<JsonElement>("/api/users/me/recommendations");Assert.Equal(100,matched.GetProperty("items")[0].GetProperty("matchPercentage").GetInt32());Assert.Equal(72,matched.GetProperty("items")[0].GetProperty("assessmentScore").GetDecimal());
  using var change=new HttpRequestMessage(HttpMethod.Put,"/api/users/me/access-needs"){Content=JsonContent.Create(input)};change.Headers.TryAddWithoutValidation("If-Match",tag);Assert.Equal(HttpStatusCode.OK,(await c.SendAsync(change)).StatusCode);
  using var stale=new HttpRequestMessage(HttpMethod.Put,"/api/users/me/access-needs"){Content=JsonContent.Create(input)};stale.Headers.TryAddWithoutValidation("If-Match",tag);Assert.Equal(HttpStatusCode.PreconditionFailed,(await c.SendAsync(stale)).StatusCode);
  using var b=f.Client();await LoginAsync(b,other);Assert.Empty((await b.GetFromJsonAsync<JsonElement>("/api/users/me/access-needs")).GetProperty("accessibilityNeeds").EnumerateArray());Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync("/api/users/me/recommendations?userId=forged")).StatusCode);
 }
 [Fact]public async Task Needs_EnforceRoleCsrf_AndRejectMassAssignmentAndInventedCodes()
 {
  using var f=new ProfileSqliteFixture();using var c=f.Client();Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/users/me/access-needs")).StatusCode);await LoginAsync(c,await f.Account());Assert.Equal(HttpStatusCode.BadRequest,(await c.PutAsJsonAsync("/api/users/me/access-needs",new{})).StatusCode);await RefreshCsrfAsync(c);Assert.Equal(HttpStatusCode.BadRequest,(await c.PutAsJsonAsync("/api/users/me/access-needs",new{accessibilityNeeds=new[]{"invented"},routePreferences=Array.Empty<string>(),guidanceMethod="both"})).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await c.PutAsJsonAsync("/api/users/me/access-needs",new{accessibilityNeeds=Array.Empty<string>(),routePreferences=Array.Empty<string>(),guidanceMethod="both",userId="forged"})).StatusCode);using var admin=f.Client();await LoginAsync(admin,await f.Account("Admin"),"Admin");Assert.Equal(HttpStatusCode.Forbidden,(await admin.GetAsync("/api/users/me/recommendations")).StatusCode);
 }
}
