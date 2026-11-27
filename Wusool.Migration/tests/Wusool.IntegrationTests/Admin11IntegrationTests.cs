using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Catalog;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

public sealed class Admin11IntegrationTests
{
    [Fact]
    public async Task MobileNavigation_PublicationAndRuntime_PreserveLegacyDefaultAndStrongVersions()
    {
        using var f = new ProfileSqliteFixture(); var a = await f.AdminAccount(); var u = await f.Account();
        using var admin = f.Client(); using var user = f.Client(); await LoginAsync(admin,a,"Admin"); await LoginAsync(user,u);
        const string path = "/admin/actions/admin/ui/navigation/publish/save?portal=user&language=en";
        var body = new { items = new[]{new{label="Settings",href="/user/html/account-settings.html",visible=true}},showLabelsOnMobile=false };
        async Task<HttpResponseMessage> Save(bool create,string? tag=null) {using var r=new HttpRequestMessage(HttpMethod.Post,path){Content=JsonContent.Create(body)}; r.Headers.TryAddWithoutValidation(create?"If-None-Match":"If-Match",create?"*":tag);return await admin.SendAsync(r);}
        Assert.Equal(HttpStatusCode.BadRequest,(await Save(true)).StatusCode); await RefreshCsrfAsync(admin);
        var saved=await Save(true);Assert.Equal(HttpStatusCode.OK,saved.StatusCode);Assert.Equal(HttpStatusCode.PreconditionFailed,(await Save(true)).StatusCode);
        var runtime=await user.GetFromJsonAsync<JsonElement>("/api/ui/runtime?route=/user/html/account-settings.html&language=en");
        Assert.False(runtime.GetProperty("navigation").GetProperty("showLabelsOnMobile").GetBoolean());
        Assert.True(Wusool.Web.Configuration.PortalUiConfiguration.Decode<Wusool.Web.Configuration.PortalNavigationInput>("{\"items\":[]}").ShowLabelsOnMobile);
        using var denied=new HttpRequestMessage(HttpMethod.Post,path){Content=JsonContent.Create(body)};await RefreshCsrfAsync(user);Assert.Equal(HttpStatusCode.Forbidden,(await user.SendAsync(denied)).StatusCode);
    }

    [Fact]
    public async Task PublishedRequirements_UseScopedMembership_ExcludeDraftsAndUnverifiedClaims()
    {
        using var f=new ProfileSqliteFixture();var setup=await ManagementIntegrationTests.Setup(f);using var admin=setup.admin;using var org=f.Client();await LoginAsync(org,setup.representative,"Organization");
        Guid id,other,feature;using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var b=new Branch{Id=Guid.NewGuid(),OrganizationId=setup.org,Name="TEST-ONLY checklist branch",Status="draft"};db.Add(b);id=b.Id;var o=new Organization{Id=Guid.NewGuid(),Name="Other tenant",Status="active",ApprovalStatus="approved"};db.Add(o);var foreign=new Branch{Id=Guid.NewGuid(),OrganizationId=o.Id,Name="Other branch",Status="draft"};db.Add(foreign);other=foreign.Id;var ft=new AccessibilityFeature{Code="fixture-checklist",Name="Verified entrance"};db.Add(ft);feature=ft.Id;db.Add(new BranchFacility{BranchId=id,FeatureId=feature,Available=true});await db.SaveChangesAsync();}
        var path=$"/org/actions/branches/{id}/published-checklist";Assert.False((await org.GetFromJsonAsync<JsonElement>(path)).GetProperty("configured").GetBoolean());
        Assert.True((await org.GetAsync($"/org/actions/branches/{other}/published-checklist")).StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound);
        var body=new{items=new[]{new{featureId=feature,title="Entrance",description="Reviewed evidence required",category="Entry",weight=5,icon="bi-door-open",required=true,enabled=true}}};
        using var req=new HttpRequestMessage(HttpMethod.Post,"/admin/actions/admin/accessibility/checklist/publish/save"){Content=JsonContent.Create(body)};req.Headers.TryAddWithoutValidation("If-None-Match","*");Assert.Equal(HttpStatusCode.OK,(await admin.SendAsync(req)).StatusCode);
        var result=await org.GetFromJsonAsync<JsonElement>(path);Assert.Equal("unknown",result.GetProperty("items")[0].GetProperty("state").GetString());Assert.Equal(JsonValueKind.Null,result.GetProperty("score").ValueKind);
        using var anon=f.Client();Assert.Equal(HttpStatusCode.Unauthorized,(await anon.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task IncidentResolution_MvcRejectsWrongRoleMissingCsrfInvalidAndStaleWrites()
    {
        using var f=new ProfileSqliteFixture();var a=await f.AdminAccount();var u=await f.Account();using var admin=f.Client();using var user=f.Client();await LoginAsync(admin,a,"Admin");await LoginAsync(user,u);
        var incident=new RuntimeIncident{Code="TEST_ONLY",Route="/admin/html/admin-error-center.html",CorrelationId=Guid.NewGuid().ToString("N"),OccurredAt=DateTimeOffset.UtcNow};using(var scope=f.Factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();db.Add(incident);await db.SaveChangesAsync();}
        const string path="/admin/actions/admin/runtime-incidents/resolve";var body=new{items=new[]{new{id=incident.Id,version=incident.Version}},reason="TEST-ONLY checked incident"};
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync(path,body)).StatusCode);await RefreshCsrfAsync(user);Assert.Equal(HttpStatusCode.Forbidden,(await user.PostAsJsonAsync(path,body)).StatusCode);await RefreshCsrfAsync(admin);
        Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync(path,new{items=body.items,reason=""})).StatusCode);Assert.Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync(path,body)).StatusCode);Assert.Equal(HttpStatusCode.PreconditionFailed,(await admin.PostAsJsonAsync(path,body)).StatusCode);
        using var verify=f.Factory.Services.CreateScope();var stored=await verify.ServiceProvider.GetRequiredService<WusoolDbContext>().Set<RuntimeIncident>().AsNoTracking().SingleAsync();Assert.NotNull(stored.ResolvedAt);
    }
}
