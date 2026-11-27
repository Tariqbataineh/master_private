using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

public sealed class Phase6ResourceTests
{
    private static async Task<(Guid organization,Guid branch)> Catalog(ProfileSqliteFixture f)
    {
        using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
        var o=new Organization{Id=Guid.NewGuid(),Name="Isolated relational test",Status="active",ApprovalStatus="approved",Version=Guid.NewGuid()};
        var b=new Branch{Id=Guid.NewGuid(),OrganizationId=o.Id,Name="فرع الاختبار",City="عمّان",Status="published",IsPublished=true,Active=true,Version=Guid.NewGuid()};
        db.AddRange(o,b);await db.SaveChangesAsync();return(o.Id,b.Id);
    }
    [Fact]
    public async Task PublicCatalog_ProjectsOnlyPublishedRows_WithoutTrackingOrNPlusOne()
    {
        using var f=new ProfileSqliteFixture();var ids=await Catalog(f);
        using(var scope=f.Factory.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
            db.Add(new Branch{Id=Guid.NewGuid(),OrganizationId=ids.organization,Name="Hidden draft",City="City",Status="draft",Active=true,Version=Guid.NewGuid()});await db.SaveChangesAsync();
        }
        using var s=f.Factory.Services.CreateScope();var reader=s.ServiceProvider.GetRequiredService<ICatalogReader>();f.Queries.Reset();
        var result=await reader.PlacesAsync(null,1,50,default);Assert.Equal(1,result.Total);Assert.Equal(ids.branch,Assert.Single(result.Items).Id);
        Assert.Equal(2,f.Queries.Commands.Count(q=>q.TrimStart().StartsWith("SELECT",StringComparison.Ordinal)));Assert.Empty(s.ServiceProvider.GetRequiredService<WusoolDbContext>().ChangeTracker.Entries());
        using var c=f.Client();Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/api/places")).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await c.GetAsync("/api/places?userId=forged")).StatusCode);
    }
    [Fact]
    public async Task SavedPlace_UsesServerOwner_Csrf_AndPublishedBranch_AndIsIdempotent()
    {
        using var f=new ProfileSqliteFixture();var ids=await Catalog(f);var user=await f.Account();var other=await f.Account();using var c=f.Client();
        Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync("/api/users/me/saved-places")).StatusCode);await LoginAsync(c,user);
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PutAsync("/api/users/me/saved-places/"+ids.branch,null)).StatusCode);await RefreshCsrfAsync(c);
        Assert.Equal(HttpStatusCode.OK,(await c.PutAsync("/api/users/me/saved-places/"+ids.branch,null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await c.PutAsync("/api/users/me/saved-places/"+ids.branch,null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await c.PutAsync("/api/users/me/saved-places/"+Guid.NewGuid(),null)).StatusCode);
        using var otherClient=f.Client();await LoginAsync(otherClient,other);Assert.Empty((await otherClient.GetFromJsonAsync<JsonElement>("/api/users/me/saved-places")).GetProperty("savedPlaces").EnumerateArray());
        using(var scope=f.Factory.Services.CreateScope())Assert.Equal(user.Id,(await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().Set<UserSavedPlace>().SingleAsync()).UserId);
        Assert.Equal(HttpStatusCode.OK,(await c.DeleteAsync("/api/users/me/saved-places/"+ids.branch)).StatusCode);
    }
    [Fact]
    public async Task Support_StrictDto_Idempotency_Ownership_AndUserAuthorization()
    {
        using var f=new ProfileSqliteFixture();var user=await f.Account();var other=await f.Account();var admin=await f.AdminAccount();using var c=f.Client();await LoginAsync(c,user);await RefreshCsrfAsync(c);
        var key=Guid.NewGuid().ToString();
        async Task<HttpResponseMessage> Send(object body){using var request=new HttpRequestMessage(HttpMethod.Post,"/api/users/me/support-requests"){Content=JsonContent.Create(body)};request.Headers.Add("Idempotency-Key",key);return await c.SendAsync(request);}
        var first=await Send(new{subject=" Help ",description=" Confirmed active support form "});Assert.Equal(HttpStatusCode.Created,first.StatusCode);
        var data=await first.Content.ReadFromJsonAsync<JsonElement>();var id=data.GetProperty("id").GetGuid();
        var again=await Send(new{subject="Help",description="Confirmed active support form"});Assert.Equal(HttpStatusCode.Created,again.StatusCode);Assert.Equal(id,(await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Conflict,(await Send(new{subject="Changed",description="other"})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Send(new{subject="Help",description="Text",requesterId=other.Id})).StatusCode);
        using var otherClient=f.Client();await LoginAsync(otherClient,other);Assert.Equal(HttpStatusCode.NotFound,(await otherClient.GetAsync("/api/users/me/support-requests/"+id)).StatusCode);
        using var adminClient=f.Client();await LoginAsync(adminClient,admin,"Admin");Assert.Equal(HttpStatusCode.Forbidden,(await adminClient.GetAsync("/api/users/me/support-requests/"+id)).StatusCode);
    }
    [Theory]
    [InlineData("notifications")]
    [InlineData("help-support")]
    [InlineData("support-request")]
    [InlineData("accessibility-preferences")]
    public async Task NewPages_AreUserOnly_WithIsolatedServerModules(string name)
    {
        using var f=new ProfileSqliteFixture();using var c=f.Client();var path="/user/html/"+name+".html";Assert.Equal(HttpStatusCode.Redirect,(await c.GetAsync(path)).StatusCode);
        var u=await f.Account();await LoginAsync(c,u);var r=await c.GetAsync(path);Assert.Equal(HttpStatusCode.OK,r.StatusCode);
        var html=await r.Content.ReadAsStringAsync();Assert.DoesNotContain("assets/wusool/app.js",html);Assert.DoesNotContain("assets/services/local.js",html);Assert.DoesNotContain("storage-adapter.js",html);
        Assert.True(r.Headers.CacheControl?.NoStore);Assert.DoesNotContain("unsafe-eval",r.Headers.GetValues("Content-Security-Policy").Single());
    }
    [Fact]
    public async Task AccessibilityPreferences_MissingIsExplicit_CreateAndConcurrentUpdatesAreProtected()
    {
        using var f=new ProfileSqliteFixture();var account=await f.Account();using var c=f.Client();await LoginAsync(c,account);await RefreshCsrfAsync(c);
        const string url="/api/users/me/accessibility-preferences";
        var missing=await c.GetFromJsonAsync<JsonElement>(url);Assert.False(missing.GetProperty("exists").GetBoolean());Assert.Equal(JsonValueKind.Null,missing.GetProperty("version").ValueKind);
        async Task<HttpResponseMessage> Save(bool create,string? token=null,object? body=null){using var req=new HttpRequestMessage(HttpMethod.Put,url){Content=JsonContent.Create(body??new{size="large",contrast=true,motion=true,focus=false,magnify=false})};req.Headers.TryAddWithoutValidation(create?"If-None-Match":"If-Match",create?"*":token);return await c.SendAsync(req);}
        var saved=await Save(true);Assert.Equal(HttpStatusCode.OK,saved.StatusCode);var tag=saved.Headers.ETag!.Tag;
        Assert.Equal(HttpStatusCode.Conflict,(await Save(true)).StatusCode);
        var updated=await Save(false,tag);Assert.Equal(HttpStatusCode.OK,updated.StatusCode);Assert.NotEqual(tag,updated.Headers.ETag!.Tag);
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Save(false,tag)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Save(false,updated.Headers.ETag.Tag,new{size="large",contrast=true,motion=true,focus=false,magnify=false,userId="forged"})).StatusCode);
        using var other=f.Client();await LoginAsync(other,await f.Account());Assert.False((await other.GetFromJsonAsync<JsonElement>(url)).GetProperty("exists").GetBoolean());
    }
    [Fact]
    public async Task EnterpriseGrant_RequiresAdmin_ExplicitSnapshot_Concurrency_AndUsageLimits()
    {
        using var f=new ProfileSqliteFixture();var ids=await Catalog(f);var user=await f.Account();var admin=await f.AdminAccount();using var c=f.Client();await LoginAsync(c,admin,"Admin");await RefreshCsrfAsync(c);
        string url="/api/organizations/"+ids.organization+"/enterprise-grant";
        object Body(int branches=2)=>new{reason="Isolated grant contract verification",startDate=DateTimeOffset.UtcNow.AddHours(-1),endDate=DateTimeOffset.UtcNow.AddDays(1),nonExpiring=false,entitlements=new{branches,organizationUsers=1,aiAnalysesPerMonth=0,serviceManagement=true,bookingManagement=false,queueManagement=false,accessibilityEvidence=false,reporting=true,auditHistory=false}};
        async Task<HttpResponseMessage> Grant(object body,bool create,string? tag=null){using var r=new HttpRequestMessage(HttpMethod.Post,url){Content=JsonContent.Create(body)};r.Headers.TryAddWithoutValidation(create?"If-None-Match":"If-Match",create?"*":tag);return await c.SendAsync(r);}
        var first=await Grant(Body(),true);Assert.Equal(HttpStatusCode.Created,first.StatusCode);var etag=first.Headers.ETag!.Tag;
        Assert.Equal(HttpStatusCode.Conflict,(await Grant(Body(),true)).StatusCode);
        var update=await Grant(Body(3),false,etag);Assert.Equal(HttpStatusCode.OK,update.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Grant(Body(),false,etag)).StatusCode);
        var read=await c.GetAsync(url);Assert.Equal(HttpStatusCode.OK,read.StatusCode);Assert.Equal(update.Headers.ETag,read.Headers.ETag);
        using var u=f.Client();await LoginAsync(u,user);await RefreshCsrfAsync(u);Assert.Equal(HttpStatusCode.Forbidden,(await u.PostAsJsonAsync(url,Body())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await u.GetAsync("/api/organizations/me/access")).StatusCode);
    }
    [Fact]
    public async Task Notifications_AreRecipientScoped_AndReadRequiresCsrfAndEditStartToken()
    {
        using var f=new ProfileSqliteFixture();var a=await f.Account();var b=await f.Account();var id=Guid.NewGuid();var version=Guid.NewGuid();
        using(var scope=f.Factory.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
            db.Add(new Wusool.Domain.Communication.UserNotification{Id=id,OwnerId=a.Id,Title="Isolated test notification",Message="Private",CreatedAt=DateTimeOffset.UtcNow,Version=version});await db.SaveChangesAsync();
        }
        using var c=f.Client();await LoginAsync(c,a);var rows=await c.GetFromJsonAsync<JsonElement>("/api/users/me/notifications");Assert.Equal(1,rows.GetProperty("total").GetInt32());
        var url="/api/users/me/notifications/"+id+"/read";Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync(url,null)).StatusCode);await RefreshCsrfAsync(c);
        Assert.Equal((HttpStatusCode)428,(await c.PostAsync(url,null)).StatusCode);
        async Task<HttpResponseMessage> Read(HttpClient client){using var req=new HttpRequestMessage(HttpMethod.Post,url);req.Headers.TryAddWithoutValidation("If-Match",'"'+version.ToString("N")+'"');return await client.SendAsync(req);}
        Assert.Equal(HttpStatusCode.OK,(await Read(c)).StatusCode);Assert.Equal(HttpStatusCode.PreconditionFailed,(await Read(c)).StatusCode);
        using var other=f.Client();await LoginAsync(other,b);await RefreshCsrfAsync(other);Assert.Equal(HttpStatusCode.NotFound,(await Read(other)).StatusCode);Assert.Equal(0,(await other.GetFromJsonAsync<JsonElement>("/api/users/me/notifications")).GetProperty("total").GetInt32());
    }
    [Fact]
    public async Task Audit_IsAdminOnly_AndHistoryCannotBeMutatedThroughTrackedEfWrites()
    {
        using var f=new ProfileSqliteFixture();var user=await f.Account();var admin=await f.AdminAccount();
        using(var scope=f.Factory.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();db.Add(new Wusool.Domain.Communication.AuditEvent{Id=Guid.NewGuid(),ActorId=user.Id,Action="isolated-test",ResourceType="test",ResourceId="private-id",OccurredAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync();
            var entry=await db.Set<Wusool.Domain.Communication.AuditEvent>().SingleAsync();entry.Action="rewrite";await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
        }
        using var c=f.Client();await LoginAsync(c,user);Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync("/api/audit")).StatusCode);
        using var a=f.Client();await LoginAsync(a,admin,"Admin");Assert.Equal(1,(await a.GetFromJsonAsync<JsonElement>("/api/audit?entityType=test")).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest,(await a.GetAsync("/api/audit?includeCredentials=true")).StatusCode);
    }
}
