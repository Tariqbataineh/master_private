using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Wusool.Application.Catalog;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Controllers;
using Wusool.Web.Tracking;
namespace Wusool.IntegrationTests;
public sealed class GoogleMapsVerificationTests
{
 [Fact]public async Task RealConfiguredGoogle_JavaScript_Routes_AndReadOnlySql()
 {
  if(Environment.GetEnvironmentVariable("WUSOOL_GOOGLE_VERIFY")!="approved-provider-requests")return;
  var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null&&!File.Exists(Path.Combine(d.FullName,"Wusool.slnx")))d=d.Parent;var folder=Path.Combine(d!.FullName,"compatibility/google-maps-verification");Directory.CreateDirectory(folder);
  var config=new ConfigurationBuilder().AddUserSecrets<Program>().AddEnvironmentVariables().Build();
  var browser=config["GoogleMaps:BrowserKey"];var server=config["GoogleMaps:ServerRoutesKey"];var provider=config["OutdoorMaps:Provider"];
  var settings=new{browserKeyPresent=!string.IsNullOrWhiteSpace(browser),serverKeyPresent=!string.IsNullOrWhiteSpace(server),providerIsGoogle=provider=="Google",googleRootScalarPresent=config["GoogleMaps"]!=null,outdoorRootScalarPresent=config["OutdoorMaps"]!=null,settingNames=config.AsEnumerable().Where(x=>x.Key.StartsWith("GoogleMaps",StringComparison.Ordinal)||x.Key.StartsWith("OutdoorMaps",StringComparison.Ordinal)).Select(x=>x.Key).ToArray()};await File.WriteAllTextAsync(Path.Combine(folder,"settings.json"),JsonSerializer.Serialize(settings,new JsonSerializerOptions{WriteIndented=true}));
  using var f=new ProfileSqliteFixture(hostingPort:7268,accounts:true);var actual=f.Factory.Services.GetRequiredService<IConfiguration>();actual["GoogleMaps:BrowserKey"]=browser;actual["GoogleMaps:ServerRoutesKey"]=server;actual["OutdoorMaps:Provider"]=provider;
  using var services=f.Factory.Services.CreateScope();var routes=services.ServiceProvider.GetRequiredService<RoadRoutes>();object routeResult;var routePassed=false;
  try{if(string.IsNullOrWhiteSpace(server)||provider!="Google")routeResult=new{passed=false,code="GOOGLE_SERVER_CONFIGURATION_MISSING"};else{var result=await routes.Compute(Guid.NewGuid(),31.9539m,35.9106m,31.9569m,35.9136m,CancellationToken.None);var data=JsonSerializer.SerializeToElement(result);routePassed=true;routeResult=new{passed=true,provider=data.GetProperty("provider").GetString(),distanceMeters=data.GetProperty("distanceMeters").GetInt32(),durationSeconds=data.GetProperty("durationSeconds").GetDouble(),geometryReturned=!string.IsNullOrEmpty(data.GetProperty("encodedPolyline").GetString()),physicalGpsTested=false};}}catch(ResourceFailure e){routeResult=new{passed=false,code=e.Code,status=e.Status};}await File.WriteAllTextAsync(Path.Combine(folder,"routes.json"),JsonSerializer.Serialize(routeResult,new JsonSerializerOptions{WriteIndented=true}));
  var sqlPassed=false;object sqlResult;try{var cs=new SqlConnectionStringBuilder(config.GetConnectionString("Wusool"));if(cs.InitialCatalog!="Wusool_Dev"||!cs.IntegratedSecurity)throw new InvalidOperationException();await using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(cs.ConnectionString).Options);await db.Database.OpenConnectionAsync();await UserPortalFinalDatabase.Guard((SqlConnection)db.Database.GetDbConnection(),"Wusool_Dev");var controller=new OutdoorMapsController(db,config,f.Factory.Services.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>()){ControllerContext=new ControllerContext{HttpContext=new DefaultHttpContext()}};controller.Request.QueryString=new QueryString("?latitude=31.9539&longitude=35.9106&radiusKm=50");var response=await controller.Nearby(31.9539,35.9106,50);var json=JsonSerializer.SerializeToElement((response as OkObjectResult)?.Value);sqlPassed=response is OkObjectResult;sqlResult=new{passed=sqlPassed,nearbyPublishedBranches=json.ValueKind==JsonValueKind.Object?json.GetProperty("items").GetArrayLength():0,readOnly=true,migrationApplied=false};}catch(Exception e)when(e is Microsoft.Data.SqlClient.SqlException or InvalidOperationException){sqlResult=new{passed=false,readOnly=true,code="READ_ONLY_SQL_INSPECTION_UNAVAILABLE"};}await File.WriteAllTextAsync(Path.Combine(folder,"sql-readonly.json"),JsonSerializer.Serialize(sqlResult,new JsonSerializerOptions{WriteIndented=true}));
  var start=new ProcessStartInfo("node"){WorkingDirectory=d.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/google-maps-verification/browser.cjs");using var p=Process.Start(start)!;var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(2));try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited){p.Kill(true);await p.WaitForExitAsync();}}_=await output;_=await error;
  Assert.True(settings.browserKeyPresent&&settings.serverKeyPresent&&settings.providerIsGoogle&&routePassed&&sqlPassed&&p.ExitCode==0,"See sanitized Google verification JSON; no keys recorded.");
 }
}
