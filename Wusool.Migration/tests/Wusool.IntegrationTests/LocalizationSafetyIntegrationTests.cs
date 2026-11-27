using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Schema.Administration;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class LocalizationSafetyIntegrationTests
{
 [Fact]public async Task NoPublishedModel_ReturnsUnknown_NotSlowOllamaOrBusinessWrites(){using var f=new ProfileSqliteFixture();var ids=await UserPortalSqlIntegrationTests.Catalog(f);var account=await f.Account();using var user=f.Client();using var anonymous=f.Client();await LoginAsync(user,account);await RefreshCsrfAsync(user);await AiBookingIntegrationTests.CheckedInFixture(f,user,account.Id,ids.org,ids.branch,ids.service);Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.PostAsync($"/api/users/me/branches/{ids.branch}/localize",null)).StatusCode);using var form=new MultipartFormDataContent();var image=new ByteArrayContent(AiNavigationIntegrationTests.Png);image.Headers.ContentType=new MediaTypeHeaderValue("image/png");form.Add(image,"file","unit-request.png");var result=await user.PostAsync($"/api/users/me/branches/{ids.branch}/localize",form);Assert.Equal(HttpStatusCode.OK,result.StatusCode);var body=await result.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal("unknown-location",body.GetProperty("state").GetString());Assert.False(body.GetProperty("verified").GetBoolean());Assert.Equal(JsonValueKind.Null,body.GetProperty("directions").ValueKind);using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Empty(await db.Set<AiAnalysisJob>().ToListAsync());Assert.Empty(await db.Set<ConfigurationVersion>().ToListAsync());}
 [Fact]public async Task CaptureCommands_RejectClientEmbeddingsAndUnverifiedLabelWrites(){using var f=new ProfileSqliteFixture();var setup=await ManagementIntegrationTests.Setup(f);using var admin=setup.admin;var ids=await UserPortalSqlIntegrationTests.Catalog(f);using var command=new HttpRequestMessage(HttpMethod.Post,$"/api/branches/{ids.branch}/localization/captures"){Content=JsonContent.Create(new{mediaId=Guid.NewGuid(),nodeId=Guid.NewGuid(),sessionId=Guid.NewGuid(),split="gallery",conditions=new[]{"normal"},sceneKind="corridor",negativeNodeId=(Guid?)null,signs=new[]{"A"},kinds=new[]{"door"},vector=new[]{1f,0f},verifiedBy="forged"})};command.Headers.Add("Idempotency-Key",Guid.NewGuid().ToString());Assert.Equal(HttpStatusCode.BadRequest,(await admin.SendAsync(command)).StatusCode);using var scope=f.Factory.Services.CreateScope();Assert.Empty(await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().Set<ConfigurationVersion>().Where(v=>v.ResourceType.StartsWith("localization-")).ToListAsync());}
}
