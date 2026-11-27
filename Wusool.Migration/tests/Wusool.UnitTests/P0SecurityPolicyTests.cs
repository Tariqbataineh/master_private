using Wusool.Web.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
using Wusool.Web.Configuration;
namespace Wusool.UnitTests;
public sealed class P0SecurityPolicyTests
{
 [Theory]
 [InlineData("/api/admin/accounts/abc/lock","POST","security.accounts.manage")]
 [InlineData("/admin/actions/admin/accounts/abc/portal-role","POST","security.accounts.manage")]
 [InlineData("/api/admin/security/permissions","GET","security.permissions.manage")]
 [InlineData("/api/admin/security/privileged-requests/a/review","POST","security.admins.manage")]
 [InlineData("/admin/actions/organizations/a/representatives","POST","security.accounts.manage")]
 [InlineData("/api/admin/reviews","GET","admin.read")]
 [InlineData("/api/admin/reviews/a/moderation","POST","admin.write")]
 public void OriginalAndMvcAliasesResolveToTheSameExplicitPolicy(string path,string method,string expected)=>Assert.Equal(expected,AdminPermissions.For(path,method));
 [Fact]public void EveryPrivilegedPolicyRequiresRecentMfa(){foreach(var code in AdminPermissions.Codes.Where(c=>c.EndsWith(".manage")))Assert.True(AdminPermissions.Sensitive(code));}
 [Theory][InlineData("Development",null,true)][InlineData("Production",null,false)][InlineData("Production","true",true)][InlineData("Development","false",false)]
 public void FrontendActivationUsesExplicitProductionOptIn(string environment,string? configured,bool expected)
 {var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["AccountIntegration:Enabled"]=configured}).Build();Assert.Equal(expected,AccountFrontend.Enabled(new EnvironmentInfo{EnvironmentName=environment},config));}
 sealed class EnvironmentInfo:IHostEnvironment{public string EnvironmentName{get;set;}="";public string ApplicationName{get;set;}="";public string ContentRootPath{get;set;}="";public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();}
}
