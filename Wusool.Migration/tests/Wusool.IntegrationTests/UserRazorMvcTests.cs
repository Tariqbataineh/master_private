using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Configuration;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;

public sealed class UserRazorMvcTests
{
 [Fact] public async Task All35Documents_AreCompiledTypedRazor_NotRawHtmlWrappers()
 {
  using var f=new ProfileSqliteFixture();using var c=f.Client();await LoginAsync(c,await f.Account());
  var env=f.Factory.Services.GetRequiredService<IWebHostEnvironment>();
  var pages=CompleteFrontendHosting.Inventory(env).Pages.Where(p=>p.Role=="User").ToArray();Assert.Equal(34,pages.Length);
  foreach(var page in pages){
   var path=Path.Combine(env.ContentRootPath,"Views/User",Path.GetFileNameWithoutExtension(page.Source)+".cshtml");
   var razor=await File.ReadAllTextAsync(path);Assert.StartsWith("@model Wusool.Web.Models.UserPages.UserPageViewModel",razor);
   Assert.DoesNotContain("Html.Raw",razor);Assert.DoesNotContain("File.ReadAllText",razor);
   var response=await c.GetAsync(page.Route);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
   var html=await response.Content.ReadAsStringAsync();Assert.Contains("name=\"wusool-renderer\" content=\"razor-mvc\"",html);
   Assert.DoesNotContain("@model",html);Assert.Contains("/migration/frontend/portal/mvc-http.js",html);
  }
 }
 [Fact] public async Task MvcProfile_BindingOwnershipCsrfAndEtags_PreserveApplicationPersistence()
 {
  using var f=new ProfileSqliteFixture();var user=await f.Account();using var c=f.Client();
  Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/user/actions/profile")).StatusCode);
  await LoginAsync(c,user);Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsJsonAsync("/user/actions/profile",UserProfileTests.Payload())).StatusCode);
  await RefreshCsrfAsync(c);
  using var create=new HttpRequestMessage(HttpMethod.Post,"/user/actions/profile"){Content=JsonContent.Create(UserProfileTests.Payload())};create.Headers.IfNoneMatch.ParseAdd("*");
  var saved=await c.SendAsync(create);Assert.Equal(HttpStatusCode.Created,saved.StatusCode);var etag=saved.Headers.ETag!.Tag;
  var dto=await c.GetFromJsonAsync<JsonElement>("/user/actions/profile");Assert.Equal("Profile test",dto.GetProperty("name").GetString());
  using var update=new HttpRequestMessage(HttpMethod.Patch,"/user/actions/profile"){Content=JsonContent.Create(new{name="MVC updated"})};update.Headers.TryAddWithoutValidation("If-Match",etag);Assert.Equal(HttpStatusCode.OK,(await c.SendAsync(update)).StatusCode);
  using var stale=new HttpRequestMessage(HttpMethod.Patch,"/user/actions/profile"){Content=JsonContent.Create(new{name="Stale"})};stale.Headers.TryAddWithoutValidation("If-Match",etag);Assert.Equal(HttpStatusCode.PreconditionFailed,(await c.SendAsync(stale)).StatusCode);
  using var forged=new HttpRequestMessage(HttpMethod.Patch,"/user/actions/profile"){Content=JsonContent.Create(new{userId="forged"})};forged.Headers.TryAddWithoutValidation("If-Match",(await c.GetAsync("/user/actions/profile")).Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.BadRequest,(await c.SendAsync(forged)).StatusCode);
  using var malformed=new HttpRequestMessage(HttpMethod.Patch,"/user/actions/profile"){Content=new StringContent("{",Encoding.UTF8,"application/json")};Assert.Equal(HttpStatusCode.BadRequest,(await c.SendAsync(malformed)).StatusCode);
  using var b=f.Client();await LoginAsync(b,await f.Account());Assert.Equal(HttpStatusCode.NotFound,(await b.GetAsync("/user/actions/profile")).StatusCode);
  using var scope=f.Factory.Services.CreateScope();Assert.Equal("MVC updated",(await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().UserProfiles.AsNoTracking().SingleAsync()).Name);
 }
 [Fact] public async Task MvcSupportAndFavorites_AreActualSelfOwnedServiceOperations()
 {
  using var f=new ProfileSqliteFixture();var catalog=await UserPortalSqlIntegrationTests.Catalog(f);using var c=f.Client();await LoginAsync(c,await f.Account());await RefreshCsrfAsync(c);
  var key=Guid.NewGuid();async Task<HttpResponseMessage> Submit(){using var r=new HttpRequestMessage(HttpMethod.Post,"/user/actions/support-requests"){Content=JsonContent.Create(new{subject="MVC fixture support",description="Isolated relational test only"})};r.Headers.Add("Idempotency-Key",key.ToString("D"));return await c.SendAsync(r);}
  var a=await Submit();var b=await Submit();Assert.Equal(HttpStatusCode.Created,a.StatusCode);Assert.Equal(HttpStatusCode.Created,b.StatusCode);Assert.Equal((await a.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString(),(await b.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString());
  Assert.Equal(HttpStatusCode.OK,(await c.PutAsync($"/user/actions/portal/favorites/branch/{catalog.branch}",null)).StatusCode);
  Assert.Single((await c.GetFromJsonAsync<JsonElement>("/user/actions/portal/favorites")).GetProperty("items").EnumerateArray());
  Assert.Equal(HttpStatusCode.OK,(await c.DeleteAsync($"/user/actions/portal/favorites/branch/{catalog.branch}")).StatusCode);
  Assert.Empty((await c.GetFromJsonAsync<JsonElement>("/user/actions/portal/favorites")).GetProperty("items").EnumerateArray());
  using var admin=f.Client();await LoginAsync(admin,await f.Account("Admin"),"Admin");Assert.Equal(HttpStatusCode.Forbidden,(await admin.GetAsync("/user/actions/support-requests")).StatusCode);
 }
 [Fact] public async Task NativeSupportForm_UsesBindingAntiforgeryIdempotencyAndOwnedPrgReceipt()
 {
  using var f=new ProfileSqliteFixture();using var c=f.Client();await LoginAsync(c,await f.Account());
  var command=Guid.NewGuid().ToString("D");Dictionary<string,string> body=new(){{"CommandId",command},{"Subject","MVC PRG support"},{"Description","TEST-only native form"}};
  Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync("/user/support-request",new FormUrlEncodedContent(body))).StatusCode);await RefreshCsrfAsync(c);
  var saved=await c.PostAsync("/user/support-request",new FormUrlEncodedContent(body));Assert.Equal(HttpStatusCode.SeeOther,saved.StatusCode);Assert.StartsWith("/user/html/support-request.html?submitted=",saved.Headers.Location!.OriginalString);
  Assert.Contains("name=\"wusool-support-receipt\"",await c.GetStringAsync(saved.Headers.Location));
  var again=await c.PostAsync("/user/support-request",new FormUrlEncodedContent(body));Assert.Equal(saved.Headers.Location,again.Headers.Location);
  body["userId"]="forged";Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync("/user/support-request",new FormUrlEncodedContent(body))).StatusCode);
  using var other=f.Client();await LoginAsync(other,await f.Account());Assert.Equal(HttpStatusCode.NotFound,(await other.GetAsync(saved.Headers.Location)).StatusCode);
 }
 [Fact] public void DynamicUserActions_AreMvc_NotApiControllers_AndSharedVerifyIsUnique()
 {
  using var f=new ProfileSqliteFixture();var actions=f.Factory.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items.OfType<ControllerActionDescriptor>().ToArray();
  var mvc=actions.Where(a=>a.AttributeRouteInfo?.Template?.StartsWith("user/actions/",StringComparison.Ordinal)==true).ToArray();Assert.True(mvc.Length>=50);
  foreach(var a in mvc){Assert.True(typeof(Controller).IsAssignableFrom(a.ControllerTypeInfo));Assert.Empty(a.ControllerTypeInfo.GetCustomAttributes(typeof(ApiControllerAttribute),true));}
  Assert.Single(actions,a=>a.AttributeRouteInfo?.Template=="api/visits/verify");
 }
}

