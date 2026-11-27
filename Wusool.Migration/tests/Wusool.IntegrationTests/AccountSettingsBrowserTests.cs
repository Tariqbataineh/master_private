using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Wusool.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace Wusool.IntegrationTests;

[Collection("User Portal browser resources")]
public sealed class AccountSettingsBrowserTests
{
    [Fact]
    public async Task IsolatedIdentityBrowser_VisualAndBehaviorVerification()
        => await RunBrowser("compatibility/account-settings-browser/browser.cjs", false);

    [Fact]
    public async Task DevelopmentLogin_NavigatesOnlyToAccountSettings()
        => await RunBrowser("compatibility/account-settings-browser/navigation.cjs", true);

    private static async Task RunBrowser(string script, bool pilot)
    {
        // Relational, isolated UI configuration and Identity; never SQL Server.
        using var fixture=new ProfileSqliteFixture(browser:pilot,hostingPort:7179);
        var account=await fixture.Account();var user=new {Id=account.Id};var email=account.Email;var password=account.Password;
        var root=new DirectoryInfo(AppContext.BaseDirectory);while(root is not null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;Assert.NotNull(root);
        var start=new ProcessStartInfo("node") {WorkingDirectory=root.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add(script);
        start.Environment["NODE_USE_SYSTEM_CA"]="1"; // Trust the same Windows development CA; never bypass TLS validation.
        using var process=Process.Start(start)!;await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{id=user.Id,email,password}));await process.StandardInput.FlushAsync();
        var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));try{await process.WaitForExitAsync(timeout.Token);}finally{if(!process.HasExited)process.Kill(true);}
        _=await stderr;Assert.Equal(0,process.ExitCode);Assert.Contains("BROWSER_PASS",await stdout);
    }
}
