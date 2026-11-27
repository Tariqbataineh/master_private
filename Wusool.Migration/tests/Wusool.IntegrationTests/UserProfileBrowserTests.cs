using System.Diagnostics;
using System.Text.Json;

namespace Wusool.IntegrationTests;

[Collection("User Portal browser resources")]
public sealed class UserProfileBrowserTests
{
    [Fact]
    public async Task RelationalProfile_RealFormCareerCvAndVisualCompatibility()
    {
        using var fixture=new ProfileSqliteFixture(browser:true);var account=await fixture.Account();
        var root=new DirectoryInfo(AppContext.BaseDirectory);while(root is not null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;Assert.NotNull(root);
        var start=new ProcessStartInfo("node"){WorkingDirectory=root.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/user-razor-mvc/profile-browser.cjs");
        using var process=Process.Start(start)!;await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{id=account.Id,email=account.Email,password=account.Password}));await process.StandardInput.FlushAsync();var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(4));try{await process.WaitForExitAsync(timeout.Token);}finally{if(!process.HasExited)process.Kill(true);}await stderr;Assert.Equal(0,process.ExitCode);Assert.Contains("BROWSER_PASS",await stdout);
    }
}
