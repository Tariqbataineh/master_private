using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wusool.Application.Catalog;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Controllers;
using Wusool.Web.Tracking;
namespace Wusool.IntegrationTests;
public sealed class GoogleMapsContractTests
{
 [Fact]public void PublicConfiguration_DoesNotExposeServerCredential()
 {
  using var f=new ProfileSqliteFixture();using var scope=f.Factory.Services.CreateScope();var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"OutdoorMaps:Provider","Google"},{"GoogleMaps:BrowserKey","unit-public-marker-not-a-real-key"},{"GoogleMaps:ServerRoutesKey","unit-private-marker-not-a-real-key"}}).Build();var controller=new OutdoorMapsController(scope.ServiceProvider.GetRequiredService<WusoolDbContext>(),config,scope.ServiceProvider.GetRequiredService<IHostEnvironment>());var json=JsonSerializer.Serialize(((OkObjectResult)controller.Config()).Value);Assert.Contains("Google",json);Assert.DoesNotContain("unit-private-marker",json);Assert.Contains("routesConfigured",json);
 }
 [Fact]public async Task MissingGoogleServerKey_FailsClosed_NoAlternateProviderSuccess()
 {
  using var f=new ProfileSqliteFixture();using var scope=f.Factory.Services.CreateScope();var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"OutdoorMaps:Provider","Google"}}).Build();var service=new RoadRoutes(scope.ServiceProvider.GetRequiredService<IHttpClientFactory>(),config,scope.ServiceProvider.GetRequiredService<IHostEnvironment>());var error=await Assert.ThrowsAsync<ResourceFailure>(()=>service.Compute(Guid.NewGuid(),31.9539m,35.9106m,31.9569m,35.9136m,CancellationToken.None));Assert.Equal("GOOGLE_ROUTES_UNCONFIGURED",error.Code);Assert.Equal(503,error.Status);Assert.Null(service.SharedRoute(Guid.NewGuid(),31,35));
 }
}
