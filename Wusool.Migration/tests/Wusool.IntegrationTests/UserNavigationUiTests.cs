using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Schema.Navigation;
using Wusool.Domain.Schema.Catalog;
namespace Wusool.IntegrationTests;
[Collection("User Portal browser resources")]
public sealed class UserNavigationUiTests
{
 [Fact]public async Task OriginalManualNavigationControls_UsePublishedMap_Proof_SequentialConfirmation(){
  using var f=new ProfileSqliteFixture(browser:true,hostingPort:7293,accounts:true);var user=await f.Account();var ids=await UserPortalSqlIntegrationTests.Catalog(f);Guid fromId,toId;
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var floor=new BranchFloor{BranchId=ids.branch,Key="TEST-floor",Name="TEST-ONLY authored floor"};var map=new NavigationVersion{BranchId=ids.branch,Number=1,State="published",PublishedById=user.Id,PublishedAt=DateTimeOffset.UtcNow};var from=new NavigationNode{NavigationVersionId=map.Id,FloorId=floor.Id,Key="entry",Label="TEST-ONLY entry"};var to=new NavigationNode{NavigationVersionId=map.Id,FloorId=floor.Id,Key="desk",Label="TEST-ONLY desk"};fromId=from.Id;toId=to.Id;db.AddRange(floor,map,from,to,new NavigationEdge{NavigationVersionId=map.Id,FromNodeId=from.Id,ToNodeId=to.Id,Accessible=true,Instruction="TEST-ONLY authored edge; not real physical navigation"});await db.SaveChangesAsync();}
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;var start=new ProcessStartInfo("node"){WorkingDirectory=root!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/user-portal-final/navigation-ui.cjs");start.Environment["NODE_USE_SYSTEM_CA"]="1";using var p=Process.Start(start)!;await p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{user.Email,user.Password,branchId=ids.branch,fromId,toId}));p.StandardInput.Close();var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited)p.Kill(true);}_=await error;Assert.True(p.ExitCode==0,"Original navigation UI failed; inspect navigation-ui-results.json, no secrets.");Assert.Contains("NAVIGATION_UI_PASS",await output);
 }
}
