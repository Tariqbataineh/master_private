using System.Reflection;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Configuration.UserSecrets;
namespace Wusool.IntegrationTests;
public sealed class GoogleConfigurationEnvironmentTests
{
 [Fact]public async Task InspectActualDefaultConfigurationChain_WithoutStartingHostOrDatabase()
 {
  if(Environment.GetEnvironmentVariable("WUSOOL_GOOGLE_ENV_DIAGNOSTIC")!="approved-no-secret-output")return;
  var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null&&!File.Exists(Path.Combine(d.FullName,"Wusool.slnx")))d=d.Parent;
  var web=Path.Combine(d!.FullName,"src/Wusool.Web");var states=new List<object>();
  foreach(var environment in new[]{"Development","Production"}){
   var builder=WebApplication.CreateBuilder(new WebApplicationOptions{ApplicationName=typeof(Program).Assembly.GetName().Name,ContentRootPath=web,EnvironmentName=environment,Args=[]});
   var providers=((IConfigurationRoot)builder.Configuration).Providers.Select(p=>new{type=p.GetType().Name,file=p is JsonConfigurationProvider json?Path.GetFileName(json.Source.Path):null,browserValuePresent=p.TryGet("GoogleMaps:BrowserKey",out var browser)&&!string.IsNullOrWhiteSpace(browser),serverValuePresent=p.TryGet("GoogleMaps:ServerRoutesKey",out var server)&&!string.IsNullOrWhiteSpace(server),providerIsGoogle=p.TryGet("OutdoorMaps:Provider",out var selected)&&selected=="Google"}).ToArray();
   states.Add(new{environment=builder.Environment.EnvironmentName,browserKeyPresent=!string.IsNullOrWhiteSpace(builder.Configuration["GoogleMaps:BrowserKey"]),serverKeyPresent=!string.IsNullOrWhiteSpace(builder.Configuration["GoogleMaps:ServerRoutesKey"]),providerIsGoogle=builder.Configuration["OutdoorMaps:Provider"]=="Google",userSecretsProviderLoaded=providers.Any(p=>p.file=="secrets.json"),sqlConnectionPresent=!string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("Wusool")),providersInIncreasingPrecedence=providers});
  }
  var file=Path.Combine(d.FullName,"compatibility/google-maps-verification/environment.json");var identity=OperatingSystem.IsWindows()?WindowsIdentity.GetCurrent().Name:Environment.UserName;
  await File.WriteAllTextAsync(file,JsonSerializer.Serialize(new{identity,userProfile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),applicationData=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),userSecretsId=typeof(Program).Assembly.GetCustomAttribute<UserSecretsIdAttribute>()?.UserSecretsId,shellAspNetCoreEnvironment=Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),shellDotnetEnvironment=Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT"),applicationHostStarted=false,databaseOpened=false,states},new JsonSerializerOptions{WriteIndented=true}));
  Assert.Equal("wusool-migration-foundation-web",typeof(Program).Assembly.GetCustomAttribute<UserSecretsIdAttribute>()?.UserSecretsId);
 }
}
