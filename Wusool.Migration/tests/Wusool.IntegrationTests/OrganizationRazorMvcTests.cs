using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Configuration;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;

[Collection("WusoolCrossRoleSqlSerial")]
public sealed class OrganizationRazorMvcTests
{
 internal static object BranchBody()=>new{name="TEST-ONLY Razor branch",code="TEST",type="main",city="Amman",district="TEST-ONLY district",address="TEST-ONLY, not a physical destination",phone="0790000000",email=(string?)null,description="Temporary software verification",governorate=(string?)null,googlePlaceId=(string?)null,latitude=(decimal?)32.0m,longitude=(decimal?)35.9m,active=true,detailsComplete=true,services=Array.Empty<string>()};
 internal static async Task<HttpResponseMessage> Post(HttpClient c,string path,object? body=null,string? etag=null,bool create=false)
 {
  var q=new HttpRequestMessage(HttpMethod.Post,path);if(body!=null)q.Content=JsonContent.Create(body);
  if(etag!=null)q.Headers.TryAddWithoutValidation("If-Match",etag);if(create){q.Headers.TryAddWithoutValidation("If-None-Match","*");q.Headers.Add("Idempotency-Key",Guid.NewGuid().ToString());}return await c.SendAsync(q);
 }
 [Fact] public async Task All35OrganizationPages_AreTypedCompiledRazor_AndPreserveRoleBoundaries()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create(accounts:true);var f=sqlFixture.Fixture;var s=await ManagementIntegrationTests.Setup(f);using var admin=s.admin;using var org=f.Client();await LoginAsync(org,s.representative,"Organization");using var anonymous=f.Client();using var user=f.Client();await LoginAsync(user,await f.Account());
  var env=f.Factory.Services.GetRequiredService<IWebHostEnvironment>();var pages=CompleteFrontendHosting.Inventory(env).Pages.Where(p=>p.Source.StartsWith("org/html/",StringComparison.Ordinal)).ToArray();Assert.Equal(35,pages.Length);
  foreach(var p in pages){Assert.Equal("Views/Organization/"+Path.GetFileNameWithoutExtension(p.Source)+".cshtml",p.RazorView);var text=await File.ReadAllTextAsync(Path.Combine(env.ContentRootPath,p.RazorView!));Assert.StartsWith("@model Wusool.Web.Models.OrganizationPages.OrganizationPageViewModel",text);Assert.DoesNotContain("Html.Raw",text);Assert.DoesNotContain("ReadAllText",text);
   var r=await org.GetAsync(p.Route);Assert.True(r.StatusCode==HttpStatusCode.OK,p.Route+" returned "+r.StatusCode);Assert.Contains("organization-razor-mvc",await r.Content.ReadAsStringAsync());
   if(p.Role==null){Assert.Equal(HttpStatusCode.OK,(await anonymous.GetAsync(p.Route)).StatusCode);continue;}
   var denied=await anonymous.GetAsync(p.Route);Assert.Equal(HttpStatusCode.Redirect,denied.StatusCode);Assert.StartsWith("/org/html/organization-login.html",denied.Headers.Location!.OriginalString);Assert.Contains("returnTo=",denied.Headers.Location.OriginalString);
   Assert.Equal(HttpStatusCode.Forbidden,(await user.GetAsync(p.Route)).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await admin.GetAsync(p.Route)).StatusCode);
  }
 }
 [Fact] public async Task MvcBranchSettingsSupport_UseRealServices_CsrfVersionsOwnershipAndPersistence()
 {using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;await VerifyOperations(f);}
 internal static async Task<(Guid branch,Guid organization,TestAccount representative)> VerifyOperations(ProfileSqliteFixture f)
 {
  var s=await ManagementIntegrationTests.Setup(f);using var admin=s.admin;using var c=f.Client();await LoginAsync(c,s.representative,"Organization");
  Assert.Equal(HttpStatusCode.BadRequest,(await Post(c,"/org/actions/organizations/me/branches",BranchBody(),create:true)).StatusCode);await RefreshCsrfAsync(c);
  var created=await Post(c,"/org/actions/organizations/me/branches",BranchBody(),create:true);Assert.True(created.StatusCode==HttpStatusCode.Created,await created.Content.ReadAsStringAsync());var row=await created.Content.ReadFromJsonAsync<JsonElement>();var id=row.GetProperty("id").GetGuid();var version=created.Headers.ETag!.Tag;
  Assert.Equal(HttpStatusCode.PreconditionRequired,(await Post(c,$"/org/actions/branches/{id}/save",BranchBody())).StatusCode);
  var saved=await Post(c,$"/org/actions/branches/{id}/save",BranchBody(),version);Assert.Equal(HttpStatusCode.OK,saved.StatusCode);Assert.Equal(HttpStatusCode.PreconditionFailed,(await Post(c,$"/org/actions/branches/{id}/save",BranchBody(),version)).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await Post(c,$"/org/actions/branches/{id}/save",new{name="Injected",organizationId=Guid.NewGuid()},saved.Headers.ETag!.Tag)).StatusCode);
  var settings=await c.GetFromJsonAsync<JsonElement>("/org/actions/organizations/me/settings");var input=new{contact=new{email="test-only@example.invalid",phone=(string?)null,address="TEST-ONLY",website=(string?)null,description="TEST-ONLY"},representative=(object?)null};
  var tag='"'+settings.GetProperty("version").GetGuid().ToString("N")+'"';Assert.Equal(HttpStatusCode.OK,(await Post(c,"/org/actions/organizations/me/settings/edit",input,tag)).StatusCode);Assert.Equal(HttpStatusCode.PreconditionFailed,(await Post(c,"/org/actions/organizations/me/settings/edit",input,tag)).StatusCode);
  var key=Guid.NewGuid().ToString();for(int i=0;i<2;i++){using var q=new HttpRequestMessage(HttpMethod.Post,"/org/actions/organizations/me/support-requests"){Content=JsonContent.Create(new{subject="TEST-ONLY MVC request",description="Temporary fixture"})};q.Headers.Add("Idempotency-Key",key);Assert.Equal(HttpStatusCode.OK,(await c.SendAsync(q)).StatusCode);}
  var list=await c.GetFromJsonAsync<JsonElement>("/org/actions/organizations/me/branches");Assert.Contains(list.GetProperty("items").EnumerateArray(),x=>x.GetProperty("id").GetGuid()==id);
  using var stranger=f.Client();await LoginAsync(stranger,await f.Account());Assert.Equal(HttpStatusCode.Forbidden,(await stranger.GetAsync($"/org/actions/branches/{id}")).StatusCode);using var anon=f.Client();Assert.Equal(HttpStatusCode.Unauthorized,(await anon.GetAsync($"/org/actions/branches/{id}")).StatusCode);
  using var check=f.Factory.Services.CreateScope();var db=check.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(s.org,(await db.Set<Wusool.Domain.Catalog.Branch>().AsNoTracking().SingleAsync(b=>b.Id==id)).OrganizationId);Assert.Single(await db.Set<Wusool.Domain.Communication.SupportRequest>().AsNoTracking().Where(r=>r.OrganizationId==s.org).ToListAsync());return (id,s.org,s.representative);
 }
 [Fact] public async Task OrganizationTransport_UsesPostCommands_AndLeavesSharedAiAuthApisIntact()
 {
  using var sqlFixture=CrossRoleSqlFixture.Create();var f=sqlFixture.Fixture;var env=f.Factory.Services.GetRequiredService<IWebHostEnvironment>();var script=await File.ReadAllTextAsync(Path.Combine(env.WebRootPath,"migration/organization/mvc-http.js"));Assert.DoesNotContain("/user/actions",script);Assert.Contains("'/org/actions' + path",script);Assert.Contains("target + '/' + suffix",script);Assert.Contains("? 'POST' : method",script);
 }
}


