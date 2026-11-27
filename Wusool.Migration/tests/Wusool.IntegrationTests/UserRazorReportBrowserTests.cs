using System.Diagnostics;
using System.Text.Json;
namespace Wusool.IntegrationTests;
[Collection("User Portal browser resources")]
public sealed class UserRazorReportBrowserTests
{
 [Fact]public async Task ActualReportDialogs_UseMvcCommands(){
  using var f=new ProfileSqliteFixture(browser:true,hostingPort:7294,accounts:true);var user=await f.Account();var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;
  var start=new ProcessStartInfo("node"){WorkingDirectory=root!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/user-razor-mvc/report-probe.cjs");start.Environment["NODE_USE_SYSTEM_CA"]="1";using var p=Process.Start(start)!;await p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(user));p.StandardInput.Close();var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(2));try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited)p.Kill(true);}_=await stdout;_=await stderr;Assert.True(p.ExitCode==0,"See sanitized report-probe.json; no SQL Server access.");
 }
}
