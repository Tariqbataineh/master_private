using System.Diagnostics;
using System.Text.Json;
namespace Wusool.IntegrationTests;
[Collection("User Portal browser resources")]
public sealed class AccountCompletionBrowserTests
{
 [Fact]public async Task ActualForms_LoginChangePasswordAndLogout_WithoutBrowserPersistence(){
  using var f=new ProfileSqliteFixture(registration:true,hostingPort:7193,accounts:true);var account=await f.Account();using var client=f.Client();
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root is not null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;Assert.NotNull(root);
  var start=new ProcessStartInfo("node"){WorkingDirectory=root.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/accounts-completion/browser.cjs");start.Environment["NODE_USE_SYSTEM_CA"]="1";
  using var process=Process.Start(start)!;await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{email=account.Email,password=account.Password,id=account.Id}));process.StandardInput.Close();var output=process.StandardOutput.ReadToEndAsync();var errors=process.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));try{await process.WaitForExitAsync(timeout.Token);}finally{if(!process.HasExited)process.Kill(true);}_=await errors;Assert.Equal(0,process.ExitCode);Assert.Contains("ACCOUNTS_BROWSER_PASS",await output);
 }
}
