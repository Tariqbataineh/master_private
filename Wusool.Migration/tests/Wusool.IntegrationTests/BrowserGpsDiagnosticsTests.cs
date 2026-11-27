using System.Diagnostics;
using System.Text.Json;
namespace Wusool.IntegrationTests;
public sealed class BrowserGpsDiagnosticsTests
{
 [Fact] public async Task Accuracy135_IsRejectedBeforeTrackingLookup()
 {
  // Negative HTTP validation fixture, not a browser GPS observation or live-tracking proof.
  using var f=new ProfileSqliteFixture();var user=await f.Account();using var client=f.Client();await Wusool.Tests.AuthenticationWebFactory.LoginAsync(client,user);await Wusool.Tests.AuthenticationWebFactory.RefreshCsrfAsync(client);
  var response=await AiNavigationIntegrationTests.Send(client,System.Net.Http.HttpMethod.Post,$"/user/actions/outdoor/{Guid.NewGuid()}/position",new{latitude=31m,longitude=35m,accuracy=135d,observedAt=DateTimeOffset.UtcNow},Guid.NewGuid());
  Assert.Equal(System.Net.HttpStatusCode.BadRequest,response.StatusCode);using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());Assert.Equal("GPS_UNRELIABLE",json.RootElement.GetProperty("code").GetString());
 }
 [Fact] public async Task RealBrowserPermission_NoInjectedPosition_NoSqlServerWrites()
 {
  if(Environment.GetEnvironmentVariable("WUSOOL_REAL_GPS_DIAGNOSTIC")!="owner-visible-permission")return;
  using var f=new ProfileSqliteFixture(hostingPort:7268,accounts:true);
  var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null&&!File.Exists(Path.Combine(d.FullName,"Wusool.slnx")))d=d.Parent;
  var start=new ProcessStartInfo("node"){WorkingDirectory=d!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("artifacts/e2e-booking-google-tracking/gps-probe.cjs");
  using var p=Process.Start(start)!;var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(110));try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited){p.Kill(true);await p.WaitForExitAsync();}}_=await stdout;_=await stderr;
  Assert.True(p.ExitCode==0,"See safe real-gps-diagnostic.json; unavailable GPS is recorded as BLOCKED, not accepted tracking.");
 }
}
