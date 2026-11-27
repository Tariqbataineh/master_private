using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Web.Configuration;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class UserPortalRouteTests
{
 [Fact]public async Task EveryActualUserDocument_EnforcesServerRoles_AndSafeAnonymousReturnTo()
 {
  using var f=new ProfileSqliteFixture();var env=f.Factory.Services.GetRequiredService<IWebHostEnvironment>();var pages=CompleteFrontendHosting.Inventory(env).Pages.Where(p=>p.Source.StartsWith("user/html/",StringComparison.Ordinal)).ToArray();
  var sourceRoot=Path.GetFullPath(Path.Combine(env.ContentRootPath,"../../..","user/html"));
  Assert.Equal(Directory.GetFiles(sourceRoot,"*.html").Length,pages.Length);
  using var anonymous=f.Client();using var user=f.Client();using var admin=f.Client();using var organization=f.Client();Assert.Equal(HttpStatusCode.OK,(await LoginAsync(user,await f.Account())).StatusCode);Assert.Equal(HttpStatusCode.OK,(await LoginAsync(admin,await f.Account("Admin"),"Admin")).StatusCode);
  var member=await f.Account("Organization");var catalog=await UserPortalSqlIntegrationTests.Catalog(f);
  using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<Wusool.Infrastructure.Persistence.WusoolDbContext>();db.Add(new Wusool.Domain.Catalog.OrganizationMembership{OrganizationId=catalog.org,UserId=member.Id,MembershipRole="owner",Active=true,AllBranches=true});await db.SaveChangesAsync();}
  Assert.Equal(HttpStatusCode.OK,(await LoginAsync(organization,member,"Organization")).StatusCode);
  foreach(var page in pages){
   var denied=await anonymous.GetAsync(page.Route+"?source=route-check");Assert.Equal(HttpStatusCode.Redirect,denied.StatusCode);var location=denied.Headers.Location!;Assert.Contains("/visitor/html/login.html",location.ToString());Assert.Contains(Uri.EscapeDataString(page.Route),location.ToString(),StringComparison.OrdinalIgnoreCase);
   var allowed=await user.GetAsync(page.Route);Assert.True(allowed.StatusCode==HttpStatusCode.OK,page.Route+": "+allowed.StatusCode);Assert.Contains("<html",await allowed.Content.ReadAsStringAsync(),StringComparison.OrdinalIgnoreCase);Assert.True(allowed.Headers.CacheControl?.NoStore);
   Assert.Equal(HttpStatusCode.Forbidden,(await admin.GetAsync(page.Route)).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await organization.GetAsync(page.Route)).StatusCode);
  }
 }
}

