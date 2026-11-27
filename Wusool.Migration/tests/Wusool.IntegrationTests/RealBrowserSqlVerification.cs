using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wusool.Infrastructure;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Configuration;
using Xunit.Abstractions;

namespace Wusool.IntegrationTests;

public sealed class RealBrowserSqlFactAttribute : FactAttribute
{
    public RealBrowserSqlFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("WUSOOL_PHASE3D_STEP3_APPROVAL") != "DESKTOP-D59CRII/Wusool_Dev" &&
            Environment.GetEnvironmentVariable("WUSOOL_PHASE3D_STEP3B_APPROVAL") != "DESKTOP-D59CRII/Wusool_Dev")
            Skip = "Requires separate explicit owner approval for ONE temporary SQL User and real-browser verification.";
    }
}

public sealed class RealBrowserSqlVerification(ITestOutputHelper output)
{
    [RealBrowserSqlFact]
    public async Task RealBrowser_LoginRestartLogout_WithExactIdentityCleanup()
    {
        Assert.True(OperatingSystem.IsWindows());
        if (!OperatingSystem.IsWindows()) return;
        Assert.Equal("DESKTOP-D59CRII\\user", WindowsIdentity.GetCurrent().Name);
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName,"Wusool.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        var solution = root.FullName;
        var configuration = new ConfigurationBuilder().AddUserSecrets<Program>(optional:false).Build();
        Assert.Equal("Server=.;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool.Dev", configuration.GetConnectionString("Wusool"));
        Assert.False(configuration.GetValue<bool>("VisitorLoginIntegration:Enabled"));
        var environment = new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = "Development" };
        var pilot = new VisitorLoginIntegration(environment, configuration);
        Assert.NotNull(pilot.KeyPath);
        pilot.VerifyKeyDirectory();
        foreach (var file in Directory.GetFiles(pilot.KeyPath,"*.xml"))
        {
            var key = System.Xml.Linq.XDocument.Load(file);
            Assert.Contains(key.Descendants(), x => x.Name.LocalName == "encryptedSecret");
            Assert.Contains("DpapiXmlDecryptor", key.ToString());
        }
        Assert.NotEmpty(Directory.GetFiles(pilot.KeyPath,"*.xml"));
        using (var prior = JsonDocument.Parse(File.ReadAllText(Path.Combine(solution,"compatibility/phase3c-results.json"))))
        {
            Assert.True(prior.RootElement.GetProperty("CleanupSucceeded").GetBoolean());
            Assert.All(prior.RootElement.GetProperty("After").EnumerateObject(), x => Assert.Equal(0,x.Value.GetInt32()));
        }
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.ClearProviders());
        services.AddDataProtection();
        services.AddInfrastructure(configuration); // Production SQL/Identity registration, no store replacements.
        using var provider = services.BuildServiceProvider();
        var journalDirectory = Path.Combine(solution,"compatibility/visitor-login-real-sql");
        Directory.CreateDirectory(journalDirectory);
        var step3b = Environment.GetEnvironmentVariable("WUSOOL_PHASE3D_STEP3B_APPROVAL") == "DESKTOP-D59CRII/Wusool_Dev";
        if (step3b)
        {
            using var previous = JsonDocument.Parse(File.ReadAllText(Path.Combine(journalDirectory,"results.json")));
            Assert.True(previous.RootElement.GetProperty("CleanupSucceeded").GetBoolean());
            Assert.False(previous.RootElement.GetProperty("BrowserPassed").GetBoolean());
        }
        var journal = Path.Combine(journalDirectory,step3b ? "results-step3b.json" : "results.json");
        if (File.Exists(journal))
        {
            using var prior = JsonDocument.Parse(File.ReadAllText(journal));
            Assert.True(prior.RootElement.GetProperty("CleanupSucceeded").GetBoolean(), "STOP: previous run requires exact-ID cleanup; no automatic reprovisioning.");
        }
        var run = Guid.NewGuid().ToString("N");
        var report = new Report { UserId="step3-user-"+run, RoleId="step3-role-"+run, Email="step3-"+run+"@example.invalid" };
        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
            await Guard(db);
            Assert.Equal(new[]{"20261029153843_InitialIdentityFoundation"}, (await db.Database.GetAppliedMigrationsAsync()).ToArray());
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            report.Before = await Counts(db);
            Assert.All(report.Before.Values,x=>Assert.Equal(0,x));
        }
        Save(); // Non-secret exact identifiers recorded before any write.
        var secret = "Aa1_" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        Process? host = null, browser = null;
        var hostPids = new List<int>();
        report.ProcessIds=hostPids; // Preserve real host IDs even if later browser checks fail.
        try
        {
            // Prerequisites and host readiness are checked before account provisioning.
            host = await StartHost();
            // Actual-page selector/bilingual checks occur BEFORE SQL provisioning.
            var preflightStart = new ProcessStartInfo("node") { WorkingDirectory=solution,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true };
            preflightStart.ArgumentList.Add(Path.Combine(journalDirectory,"browser.cjs"));
            preflightStart.ArgumentList.Add("--preflight");
            using (var preflight = Process.Start(preflightStart)!)
            {
                var preflightOutput = preflight.StandardOutput.ReadToEndAsync();
                var preflightError = preflight.StandardError.ReadToEndAsync();
                await preflight.WaitForExitAsync();
                Assert.Equal(0, preflight.ExitCode);
                Assert.Contains("PREFLIGHT_PASS", await preflightOutput);
                _ = await preflightError;
                output.WriteLine("Non-SQL actual-page selector and bilingual preflight passed before provisioning.");
            }
            using (var scope = provider.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
                await Guard(db);
                Assert.All((await Counts(db)).Values,x=>Assert.Equal(0,x));
                await using var transaction = await db.Database.BeginTransactionAsync();
                var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
                var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
                Require(await roles.CreateAsync(new IdentityRole {Id=report.RoleId,Name="User"}));
                var user = new IdentityUser {Id=report.UserId,Email=report.Email,UserName=report.Email,LockoutEnabled=true};
                Require(await users.CreateAsync(user,secret));
                Require(await users.AddToRoleAsync(user,"User"));
                await transaction.CommitAsync();
                report.During=await Counts(db);
                Assert.Equal(3,report.During.Values.Sum());
                Assert.Equal(1,report.During["AspNetUsers"]);Assert.Equal(1,report.During["AspNetRoles"]);Assert.Equal(1,report.During["AspNetUserRoles"]);
            }
            Save();
            var start = new ProcessStartInfo("node") { WorkingDirectory=solution,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true };
            start.ArgumentList.Add(Path.Combine(journalDirectory,"browser.cjs"));
            browser=Process.Start(start)!;
            // Anonymous pipe only: credentials never enter argv, env, a file, trace or report.
            await browser.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new {id=report.UserId,email=report.Email,password=secret}));
            await browser.StandardInput.FlushAsync();
            var stderr=browser.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
            while (await browser.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
            {
                if(line=="RESTART")
                {
                    host.Kill(entireProcessTree:true);await host.WaitForExitAsync(timeout.Token);Assert.True(host.HasExited);
                    host.Dispose();host=await StartHost();
                    await browser.StandardInput.WriteLineAsync("READY");await browser.StandardInput.FlushAsync();
                }
                else if(line.StartsWith("PASS:")) { report.Checks.Add(line[5..]); output.WriteLine(line); }
                else if(line=="BROWSER_PASS") report.BrowserPassed=true;
                else if(line=="BROWSER_FAILED") report.BrowserPassed=false;
                // Never echo unknown browser output/error strings that could include input values.
            }
            await browser.WaitForExitAsync(timeout.Token);
            _=await stderr; // Not persisted or printed.
            Assert.Equal(0,browser.ExitCode);
            Assert.True(report.BrowserPassed);
            Assert.Equal(2,hostPids.Count);Assert.NotEqual(hostPids[0],hostPids[1]);
            report.ProcessIds=hostPids;Save();
        }
        finally
        {
            try
            {
                if(browser is {HasExited:false}) {browser.Kill(true);await browser.WaitForExitAsync();}
                if(host is {HasExited:false}) {host.Kill(true);await host.WaitForExitAsync();}
                using var scope=provider.CreateScope();
                var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
                await Guard(db);
                await using var transaction=await db.Database.BeginTransactionAsync();
                var user=await db.Users.SingleOrDefaultAsync(x=>x.Id==report.UserId);
                var role=await db.Roles.SingleOrDefaultAsync(x=>x.Id==report.RoleId);
                Assert.True(user is null || user.Email==report.Email && user.UserName==report.Email);
                Assert.True(role is null || role.Name=="User");
                Assert.False(await db.UserRoles.AnyAsync(x=>x.UserId==report.UserId&&x.RoleId!=report.RoleId || x.RoleId==report.RoleId&&x.UserId!=report.UserId));
                Assert.False(await db.UserClaims.AnyAsync(x=>x.UserId==report.UserId));Assert.False(await db.UserTokens.AnyAsync(x=>x.UserId==report.UserId));
                
                if(user is not null) Require(await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().DeleteAsync(user));
                if(role is not null) Require(await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().DeleteAsync(role));
                await transaction.CommitAsync();
                report.After=await Counts(db);Assert.All(report.After.Values,x=>Assert.Equal(0,x));
                Assert.False(await db.Users.AnyAsync(x=>x.Id==report.UserId));Assert.False(await db.Roles.AnyAsync(x=>x.Id==report.RoleId));
                report.CleanupSucceeded=true;output.WriteLine("Exact-ID cleanup verified: all seven Identity tables empty.");
            }
            finally { Save();browser?.Dispose();host?.Dispose(); }
        }

        void Save()=>File.WriteAllText(journal,JsonSerializer.Serialize(report,new JsonSerializerOptions {WriteIndented=true}));
        async Task<Process> StartHost()
        {
            var start=new ProcessStartInfo("dotnet") {WorkingDirectory=Path.Combine(solution,"src/Wusool.Web"),UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            start.ArgumentList.Add("bin/Release/net10.0/Wusool.Web.dll");start.ArgumentList.Add("--urls");start.ArgumentList.Add("https://localhost:7168");
            start.Environment["DOTNET_ENVIRONMENT"]="Development";start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";
            start.Environment["VisitorLoginIntegration__Enabled"]="true";start.Environment["Logging__LogLevel__Default"]="None";
            start.Environment.Remove("ConnectionStrings__Wusool");
            var process=Process.Start(start)!;
            _=process.StandardOutput.ReadToEndAsync();_=process.StandardError.ReadToEndAsync();
            try
            {
                using var client=new HttpClient {Timeout=TimeSpan.FromSeconds(2)};
                for(var i=0;i<35;i++)
                {
                    Assert.False(process.HasExited,"Development host exited before browser verification.");
                    try { var response=await client.GetAsync("https://localhost:7168/health");if(response.IsSuccessStatusCode) {hostPids.Add(process.Id);return process;} }catch(HttpRequestException) {}catch(TaskCanceledException) {}
                    await Task.Delay(150);
                }
                throw new InvalidOperationException("Development host not ready; no certificate bypass permitted.");
            }
            catch {if(!process.HasExited) process.Kill(true);process.Dispose();throw;}
        }
    }

    private static async Task Guard(WusoolDbContext db)
    {
        await db.Database.OpenConnectionAsync();using var c=db.Database.GetDbConnection().CreateCommand();
        c.CommandText="SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')),CONVERT(nvarchar(128),SERVERPROPERTY('InstanceName')),DB_NAME(),CONVERT(nvarchar(40),CONNECTIONPROPERTY('auth_scheme'))";
        using var r=await c.ExecuteReaderAsync();Assert.True(await r.ReadAsync());Assert.Equal("DESKTOP-D59CRII",r.GetString(0));Assert.True(r.IsDBNull(1));Assert.Equal("Wusool_Dev",r.GetString(2));Assert.Contains(r.GetString(3),new[]{"NTLM","KERBEROS"});
    }
    private static async Task<Dictionary<string,int>> Counts(WusoolDbContext d)=>new()
    { ["AspNetUsers"]=await d.Users.CountAsync(),["AspNetRoles"]=await d.Roles.CountAsync(),["AspNetUserRoles"]=await d.UserRoles.CountAsync(),["AspNetUserClaims"]=await d.UserClaims.CountAsync(),["AspNetUserTokens"]=await d.UserTokens.CountAsync() };
    private static void Require(IdentityResult r)=>Assert.True(r.Succeeded,"Identity operation failed: "+string.Join(',',r.Errors.Select(x=>x.Code)));
    private sealed class Report
    {
        public string Target {get;}="DESKTOP-D59CRII/Wusool_Dev";
        public string UserId {get;init;}="";public string RoleId {get;init;}="";public string Email {get;init;}="";
        public Dictionary<string,int> Before {get;set;}=new();public Dictionary<string,int> During {get;set;}=new();public Dictionary<string,int> After {get;set;}=new();
        public List<string> Checks {get;}=[];public List<int> ProcessIds {get;set;}=[];public bool BrowserPassed {get;set;}public bool CleanupSucceeded {get;set;}
    }
}
