using System.Diagnostics;
using System.Text.Json;
namespace Wusool.IntegrationTests;
public sealed class AdminProviderIndependentBrowserTests
{
 [Fact] public async Task ActualAdminControls_MfaLogin_AnalyticsMaintenanceRulesAndTemplateEdits()
 {
  using var f=new ProfileSqliteFixture(hostingPort:7268,accounts:true);var admin=await AdminProviderIndependentTests.Admin(f);admin.Client.Dispose();
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;
  var start=new ProcessStartInfo("node"){WorkingDirectory=root!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/admin-provider-independent/browser.cjs");using var p=Process.Start(start)!;
  await p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{email=admin.Account.Email,password=admin.Account.Password,authenticatorKey=admin.Key}));p.StandardInput.Close();var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(120));try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited){p.Kill(true);await p.WaitForExitAsync();}}_=await stdout;_=await stderr;Assert.True(p.ExitCode==0,"See sanitized admin-provider-independent/browser.json; no credentials recorded.");
 }
}
