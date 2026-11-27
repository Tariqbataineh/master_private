using System.Diagnostics;
using System.Text.Json;
namespace Wusool.IntegrationTests;
public sealed class PublicUiFocusedTests
{
 [Fact] public async Task PublicChangedControls_BoundedRealBrowser()
 {
  var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null&&!File.Exists(Path.Combine(d.FullName,"Wusool.slnx")))d=d.Parent;
  using var f=new ProfileSqliteFixture(hostingPort:7268,accounts:true);
  await UserPortalSqlIntegrationTests.Catalog(f);
  var start=new ProcessStartInfo("node"){WorkingDirectory=d!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/public-razor-mvc/controls.cjs");
  using var p=Process.Start(start)!;var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(2));
  try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited){p.Kill(true);await p.WaitForExitAsync();}}
  _=await output;_=await error;Assert.True(p.ExitCode==0,"See public controls-results.json; relational SQLite browser check, not live SQL certification.");
 }
}
