using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
namespace Wusool.IntegrationTests;
[Collection("User Portal browser resources")]
public sealed class UserResponsiveTests
{
 [Fact]public async Task UserPreviewAndNavigation_StayInsideMobileViewport_InBothLanguages(){
  using var f=new ProfileSqliteFixture(browser:true,hostingPort:7292,accounts:true);var user=await f.Account();var ids=await UserPortalSqlIntegrationTests.Catalog(f);using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<Wusool.Infrastructure.Persistence.WusoolDbContext>();var org=await db.Set<Wusool.Domain.Catalog.Organization>().FindAsync(ids.org);org!.Name="TEST-ONLY software fixture organization with a long descriptive name";await db.SaveChangesAsync();}var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;
  var start=new ProcessStartInfo("node"){WorkingDirectory=root!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/user-portal-final/responsive.cjs");start.Environment["NODE_USE_SYSTEM_CA"]="1";using var p=Process.Start(start)!;await p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{user.Email,user.Password}));p.StandardInput.Close();var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited)p.Kill(true);}_=await error;Assert.True(p.ExitCode==0,"Mobile width compatibility failed; inspect responsive-results.json (no secrets).");Assert.Contains("RESPONSIVE_PASS",await output);
 }
}
