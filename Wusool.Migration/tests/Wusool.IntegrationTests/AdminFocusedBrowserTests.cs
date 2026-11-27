using System.Diagnostics;
using System.Text.Json;
namespace Wusool.IntegrationTests;
public sealed class AdminFocusedBrowserTests
{
 [Fact]public async Task ActualAdminDerivedPages_AndPublishedExtraFieldConsumer_UseRealIsolatedApis(){
  using var f=new ProfileSqliteFixture(hostingPort:7268,accounts:true);var a=await f.Account("Admin");var u=await f.Account();
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;Assert.NotNull(root);var start=new ProcessStartInfo("node"){WorkingDirectory=root.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/admin-portal/focused-browser.cjs");
  using var process=Process.Start(start)!;await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{admin=new{email=a.Email,password=a.Password},user=new{email=u.Email,password=u.Password}}));process.StandardInput.Close();var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));try{await process.WaitForExitAsync(timeout.Token);}finally{if(!process.HasExited)process.Kill(true);}var result=await output;var diagnostic=await error;Assert.True(process.ExitCode==0,"Isolated Admin browser failed: "+diagnostic+"; "+result);Assert.Contains("ADMIN_BROWSER_PASS",result);
 }
}
