using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
namespace Wusool.IntegrationTests;
[Collection("User Portal browser resources")]
public sealed class UserPortalBrowserTests
{
 [Fact]public async Task UserPages_IsolatedAuthenticatedBrowser_DesktopMobileEnglishArabic()
 {
  using var f=new ProfileSqliteFixture(hostingPort:7194,accounts:true);var account=await f.Account();var catalog=await UserPortalSqlIntegrationTests.Catalog(f);
  using(var setup=f.Factory.Services.CreateScope()){
   var db=setup.ServiceProvider.GetRequiredService<Wusool.Infrastructure.Persistence.WusoolDbContext>();
   var map=new Wusool.Domain.Schema.Navigation.NavigationVersion{BranchId=catalog.branch,Number=1,State="published",PublishedById=account.Id,PublishedAt=DateTimeOffset.UtcNow};
   var floor=new Wusool.Domain.Schema.Catalog.BranchFloor{BranchId=catalog.branch,Key="fixture-ground",Name="Fixture ground"};
   var from=new Wusool.Domain.Schema.Navigation.NavigationNode{NavigationVersionId=map.Id,FloorId=floor.Id,Key="entry",Label="Fixture reviewed entry"};
   var to=new Wusool.Domain.Schema.Navigation.NavigationNode{NavigationVersionId=map.Id,FloorId=floor.Id,Key="desk",Label="Fixture reviewed destination"};
   db.AddRange(map,floor,from,to,new Wusool.Domain.Schema.Navigation.NavigationEdge{NavigationVersionId=map.Id,FromNodeId=from.Id,ToNodeId=to.Id,Instruction="Follow the authored fixture connection",Accessible=true});await db.SaveChangesAsync();
  }
  using var client=f.Client();
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root is not null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;Assert.NotNull(root);
  var start=new ProcessStartInfo("node"){WorkingDirectory=root.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/user-razor-mvc/allpages.cjs");start.Environment["NODE_USE_SYSTEM_CA"]="1";
  using var process=Process.Start(start)!;await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{account.Email,account.Password}));process.StandardInput.Close();var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
  using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(8));try{await process.WaitForExitAsync(timeout.Token);}finally{if(!process.HasExited)process.Kill(true);}
  var errors=await stderr;Assert.True(process.ExitCode==0,errors);Assert.Contains("PORTAL_BROWSER_PASS",await stdout);
  using var scope=f.Factory.Services.CreateScope();Assert.Empty(await scope.ServiceProvider.GetRequiredService<Wusool.Infrastructure.Persistence.WusoolDbContext>().OrganizationFavorites.ToListAsync());Assert.Equal(Environment.GetEnvironmentVariable("WUSOOL_QUICK_USER_BROWSER")=="1"?2:4,await scope.ServiceProvider.GetRequiredService<Wusool.Infrastructure.Persistence.WusoolDbContext>().PlaceSubmissions.CountAsync());
 }
}

