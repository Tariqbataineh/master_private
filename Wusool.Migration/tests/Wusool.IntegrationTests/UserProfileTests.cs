using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using Wusool.Application.Profiles;
using Wusool.Infrastructure.Persistence;
using static Wusool.Tests.AuthenticationWebFactory;

namespace Wusool.IntegrationTests;

public sealed class UserProfileTests
{
    private const string Url="/api/users/me/profile";
    public static object Payload(string name="Profile test")=>new{name,phone="+962 790000000",career=new{city="عمّان",educationLevel="Other",university="Test university",major="Design",graduationYear="Class of 2026",gpa="A / four",employmentStatus="Independent",yearsExperience="Several years",skills="C#, العربية",linkedinUrl="https://example.invalid/linked",portfolioUrl="https://example.invalid/portfolio",professionalSummary="Summary\nملخص"}};
    private static async Task<HttpClient> Login(ProfileSqliteFixture f,string role="User")
    {var account=await f.Account(role);var c=f.Client();Assert.Equal(HttpStatusCode.OK,(await LoginAsync(c,account,role)).StatusCode);await RefreshCsrfAsync(c);return c;}
    public static async Task<HttpResponseMessage> Save(HttpClient c,object body,bool create=true,string? etag=null)
    {
        using var request=new HttpRequestMessage(create?HttpMethod.Post:HttpMethod.Patch,Url){Content=JsonContent.Create(body)};
        if(create)request.Headers.TryAddWithoutValidation("If-None-Match","*");else if(etag is not null)request.Headers.TryAddWithoutValidation("If-Match",etag);
        return await c.SendAsync(request);
    }
    public static byte[] Pdf(string text="test")=>Encoding.ASCII.GetBytes("%PDF-1.7\n"+text+"\n%%EOF\n");
    public static async Task<HttpResponseMessage> Upload(HttpClient c,string? etag,byte[]? bytes=null,string name="cv.pdf",string type="application/pdf")
    {
        using var form=new MultipartFormDataContent();var file=new ByteArrayContent(bytes??Pdf());file.Headers.ContentType=new(type);form.Add(file,"file",name);
        using var request=new HttpRequestMessage(HttpMethod.Put,Url+"/cv"){Content=form};if(etag is not null)request.Headers.TryAddWithoutValidation("If-Match",etag);return await c.SendAsync(request);
    }
    [Fact]
    public async Task MissingGet_DoesNotCreate_ProfileAndAllCareerFieldsPersistAcrossScopes()
    {
        using var f=new ProfileSqliteFixture();using var c=await Login(f);
        var missing=await c.GetAsync(Url);Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);Assert.Equal("PROFILE_NOT_FOUND",(await missing.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        using(var scope=f.Factory.Services.CreateScope())Assert.Equal(0,await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().UserProfiles.CountAsync());
        var saved=await Save(c,Payload());Assert.Equal(HttpStatusCode.Created,saved.StatusCode);Assert.NotNull(saved.Headers.ETag);var data=await saved.Content.ReadFromJsonAsync<JsonElement>();Assert.Equal(12,data.GetProperty("career").EnumerateObject().Count());Assert.Equal("Class of 2026",data.GetProperty("career").GetProperty("graduationYear").GetString());
        var reload=await c.GetAsync(Url);Assert.Equal(await saved.Content.ReadAsStringAsync(),await reload.Content.ReadAsStringAsync());Assert.True(reload.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.Conflict,(await Save(c,Payload())).StatusCode);
        using var s=f.Factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(1,await db.UserProfiles.CountAsync());Assert.Equal(1,await db.UserCareerProfiles.CountAsync());
    }
    [Fact]
    public async Task PartialPatch_UsesEditStartToken_AndNeverChangesIdentityEmailOrPhone()
    {
        using var f=new ProfileSqliteFixture();using var c=await Login(f);var before=await c.GetStringAsync("/api/auth/me");var first=await Save(c,Payload());var tag=first.Headers.ETag!.Tag;
        Assert.Equal((HttpStatusCode)428,(await Save(c,new{name="changed"},false)).StatusCode);
        var updated=await Save(c,new{name=" Updated ",career=new{professionalSummary=(string?)null}},false,tag);Assert.Equal(HttpStatusCode.OK,updated.StatusCode);Assert.NotEqual(tag,updated.Headers.ETag!.Tag);
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Save(c,new{name="stale"},false,tag)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Save(c,new{name="weak"},false,"W/"+tag)).StatusCode);
        Assert.Equal(before,await c.GetStringAsync("/api/auth/me"));
        using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Null((await db.Users.SingleAsync()).PhoneNumber);Assert.False((await db.Users.SingleAsync()).EmailConfirmed);
    }
    [Theory]
    [InlineData("{\"email\":\"other@example.invalid\"}")]
    [InlineData("{\"userId\":\"other\"}")]
    [InlineData("{\"role\":\"Admin\"}")]
    [InlineData("{\"career\":{\"firstName\":\"split\"}}")]
    [InlineData("{\"name\":null}")]
    [InlineData("{\"phone\":\"123\"}")]
    [InlineData("{\"name\":\"a\",\"name\":\"b\"}")]
    [InlineData("{\"career\":{\"linkedinUrl\":\"not a URL\"}}")]
    [InlineData("[]")]
    public async Task StrictDtoRejectsMassAssignmentAndInvalidInput(string json)
    {
        using var f=new ProfileSqliteFixture();using var c=await Login(f);var created=await Save(c,Payload());
        using var request=new HttpRequestMessage(HttpMethod.Patch,Url){Content=new StringContent(json,Encoding.UTF8,"application/json")};request.Headers.TryAddWithoutValidation("If-Match",created.Headers.ETag!.Tag);
        Assert.Equal(HttpStatusCode.BadRequest,(await c.SendAsync(request)).StatusCode);
    }
    [Fact]
    public async Task Authorization_CsrfAndSelfOwnershipAreIndependentOfBrowserSelectors()
    {
        using var f=new ProfileSqliteFixture();using var anon=f.Client();Assert.Equal(HttpStatusCode.Unauthorized,(await anon.GetAsync(Url)).StatusCode);Assert.Equal(HttpStatusCode.Redirect,(await anon.GetAsync("/user/html/user-profile.html")).StatusCode);
        using var admin=await Login(f,"Admin");Assert.Equal(HttpStatusCode.Forbidden,(await admin.GetAsync(Url)).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await admin.GetAsync("/user/html/user-profile.html")).StatusCode);
        using var user=await Login(f);user.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");Assert.Equal(HttpStatusCode.BadRequest,(await Save(user,Payload())).StatusCode);await RefreshCsrfAsync(user);var p=await Save(user,Payload());Assert.Equal(HttpStatusCode.Created,p.StatusCode);
        using var other=await Login(f);Assert.Equal(HttpStatusCode.NotFound,(await other.GetAsync(Url+"/cv/download")).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await other.GetAsync(Url+"?userId=forged&role=Admin")).StatusCode);
        var page=await user.GetAsync("/user/html/user-profile.html?section=career");Assert.Equal(HttpStatusCode.OK,page.StatusCode);Assert.Contains("script-src 'self'",page.Headers.GetValues("Content-Security-Policy").Single());Assert.True(page.Headers.CacheControl?.NoStore);
    }
    [Fact]
    public async Task CvUploadReplacement_DownloadAndStaleProtectionUsePrivateFilesAndTransactions()
    {
        using var f=new ProfileSqliteFixture();using var c=await Login(f);var first=await Save(c,Payload());
        var upload=await Upload(c,first.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,upload.StatusCode);var meta=await c.GetAsync(Url+"/cv");Assert.Equal(HttpStatusCode.OK,meta.StatusCode);
        var download=await c.GetAsync(Url+"/cv/download");Assert.Equal(Pdf(),await download.Content.ReadAsByteArrayAsync());Assert.Equal("attachment",download.Content.Headers.ContentDisposition?.DispositionType);Assert.Contains("nosniff",download.Headers.GetValues("X-Content-Type-Options"));
        Assert.Equal(HttpStatusCode.PreconditionFailed,(await Upload(c,first.Headers.ETag.Tag)).StatusCode);
        var replacement=await Upload(c,upload.Headers.ETag!.Tag,Pdf("replacement"));Assert.Equal(HttpStatusCode.OK,replacement.StatusCode);Assert.Single(Directory.GetFiles(f.Root));Assert.EndsWith(".cv",Directory.GetFiles(f.Root)[0]);Assert.Equal(Pdf("replacement"),await (await c.GetAsync(Url+"/cv/download")).Content.ReadAsByteArrayAsync());
        using var scope=f.Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();Assert.Equal(1,await db.UserCvDocuments.CountAsync());Assert.True((await db.UserCvDocuments.SingleAsync()).IsCurrent);
        using var other=await Login(f);await Save(other,Payload("Other isolated user"));Assert.Equal(HttpStatusCode.NotFound,(await other.GetAsync(Url+"/cv/download")).StatusCode);
        Assert.Equal((HttpStatusCode)428,(await Upload(c,null)).StatusCode);
    }
    [Theory]
    [InlineData("cv.exe","application/pdf")]
    [InlineData("cv.pdf","text/html")]
    [InlineData("cv.doc","application/msword")]
    [InlineData("cv.docx","application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    public async Task CvRejectsContentTypeAndSignatureMismatch(string name,string type)
    {
        using var f=new ProfileSqliteFixture();using var c=await Login(f);var p=await Save(c,Payload());Assert.Equal(HttpStatusCode.UnsupportedMediaType,(await Upload(c,p.Headers.ETag!.Tag,Pdf(),name,type)).StatusCode);Assert.Empty(Directory.GetFiles(f.Root));
    }
    [Fact]
    public async Task CvSizeTraversalCsrfAndFailedSqlInsertNeverClaimUploadSuccess()
    {
        using var f=new ProfileSqliteFixture();using var c=await Login(f);var p=await Save(c,Payload());var tag=p.Headers.ETag!.Tag;
        Assert.Equal((HttpStatusCode)413,(await Upload(c,tag,new byte[8388609])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Upload(c,tag,Pdf(),"../cv.pdf")).StatusCode);
        c.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");Assert.Equal(HttpStatusCode.BadRequest,(await Upload(c,tag)).StatusCode);await RefreshCsrfAsync(c);
        // Controlled failure trigger is on SQLite :memory: ONLY, not SQL Server.
        using(var scope=f.Factory.Services.CreateScope())await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().Database.ExecuteSqlRawAsync("CREATE TRIGGER IsolatedCvInsertFailure BEFORE INSERT ON UserCvDocuments BEGIN SELECT RAISE(FAIL, 'isolated upload failure'); END;");
        Assert.Equal(HttpStatusCode.ServiceUnavailable,(await Upload(c,tag)).StatusCode);Assert.Empty(Directory.GetFiles(f.Root));Assert.Equal(tag,(await c.GetAsync(Url)).Headers.ETag!.Tag);
        using var s=f.Factory.Services.CreateScope();Assert.Equal(0,await s.ServiceProvider.GetRequiredService<WusoolDbContext>().UserCvDocuments.CountAsync());
    }
    [Fact]
    public async Task ReadQueriesAreBoundedEagerAndProjected_WithoutSensitiveOverfetch()
    {
        using var f=new ProfileSqliteFixture();using var c=await Login(f);await Save(c,Payload());
        using var scope=f.Factory.Services.CreateScope();var service=scope.ServiceProvider.GetRequiredService<IUserProfileService>();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var owner=(await db.Users.SingleAsync()).Id;db.ChangeTracker.Clear();f.Queries.Reset();
        await service.GetAsync(owner,default);var queries=f.Queries.Commands.ToArray();Assert.Equal(2,queries.Length);Assert.Contains("JOIN",queries[0]);Assert.Contains("UserCareerProfiles",queries[0]);Assert.DoesNotContain("AspNetUsers",string.Join('\n',queries));Assert.DoesNotContain("StorageKey",queries[1]);Assert.DoesNotContain("Sha256",queries[1]);Assert.Empty(db.ChangeTracker.Entries());
        f.Queries.Reset();await service.GetCvAsync(owner,default);Assert.Equal(2,f.Queries.Commands.Count);Assert.DoesNotContain("UserCareerProfiles",string.Join('\n',f.Queries.Commands));
        using var sql=new WusoolDbContextFactory().CreateDbContext([]);var generated=sql.UserProfiles.AsNoTracking().Include(x=>x.Career).Where(x=>x.UserId=="OFFLINE_QUERY_REVIEW").ToQueryString();Assert.Contains("JOIN",generated);Assert.DoesNotContain("AspNetUsers",generated);Assert.False(sql.ChangeTracker.LazyLoadingEnabled&&sql.Model.GetEntityTypes().Any(e=>e.ClrType.Namespace?.Contains("Proxies")==true));
        Assert.True(sql.Model.FindEntityType(typeof(Wusool.Domain.Profiles.UserProfile))!.FindProperty("Version")!.IsConcurrencyToken);
        Assert.Contains(sql.Model.FindEntityType(typeof(Wusool.Domain.Profiles.UserCvDocument))!.GetIndexes(),i=>i.IsUnique&&i.GetFilter()=="[IsCurrent] = 1");
        Assert.False(sql.ChangeTracker.LazyLoadingEnabled);
        await using var plan=f.Connection.CreateCommand();plan.CommandText="EXPLAIN QUERY PLAN SELECT Id,OriginalName,MediaType,Size FROM UserCvDocuments WHERE UserId=$owner AND IsCurrent=1";plan.Parameters.AddWithValue("$owner",owner);var details=new List<string>();await using(var reader=await plan.ExecuteReaderAsync()){while(await reader.ReadAsync())details.Add(reader.GetString(3));}Assert.Contains(details,x=>x.Contains("INDEX",StringComparison.OrdinalIgnoreCase));
        var root=new DirectoryInfo(AppContext.BaseDirectory);while(root is not null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;Assert.NotNull(root);
        await File.WriteAllTextAsync(Path.Combine(root.FullName,"compatibility/phase5b/ef-loading.json"),JsonSerializer.Serialize(new{profileReadSelectCount=queries.Length,profileQueries=queries,cvMetadataSelectCount=f.Queries.Commands.Count,cvMetadataQueries=f.Queries.Commands.ToArray(),sqliteIndexPlan=details,sqlServerOfflineSql=generated,sqlServerExecutionPlan="NOT EXECUTED: migration/data authorization pending",lazyLoadingEnabled=sql.ChangeTracker.LazyLoadingEnabled},new JsonSerializerOptions{WriteIndented=true}));
    }
    [Fact]
    public async Task CvMissingStorageOrCorruptBytes_FailsClosedWithoutChangingCurrentMetadata()
    {
        using var f=new ProfileSqliteFixture();using var c=await Login(f);var p=await Save(c,Payload());var upload=await Upload(c,p.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,upload.StatusCode);
        var stored=Assert.Single(Directory.GetFiles(f.Root));await File.WriteAllTextAsync(stored,"corrupted fixture");Assert.Equal(HttpStatusCode.ServiceUnavailable,(await c.GetAsync(Url+"/cv/download")).StatusCode);
        File.Delete(stored);Assert.Equal(HttpStatusCode.ServiceUnavailable,(await c.GetAsync(Url+"/cv/download")).StatusCode);
        using var scope=f.Factory.Services.CreateScope();Assert.Equal(1,await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().UserCvDocuments.CountAsync());
    }
    [Fact]
    public async Task CvFailedRetiredFileDeletion_RemainsExactlyTrackedAndCurrentDownloadIsVerified()
    {
        using var f=new ProfileSqliteFixture();using var c=await Login(f);var p=await Save(c,Payload());var upload=await Upload(c,p.Headers.ETag!.Tag);Assert.Equal(HttpStatusCode.OK,upload.StatusCode);
        File.SetAttributes(Assert.Single(Directory.GetFiles(f.Root)),FileAttributes.ReadOnly);
        // A failed physical retirement never silently discards its SQL tracking record.
        Assert.Equal(HttpStatusCode.ServiceUnavailable,(await Upload(c,upload.Headers.ETag!.Tag,Pdf("new current"))).StatusCode);
        using var scope=f.Factory.Services.CreateScope();var docs=await scope.ServiceProvider.GetRequiredService<WusoolDbContext>().UserCvDocuments.AsNoTracking().ToListAsync();Assert.Equal(2,docs.Count);Assert.Single(docs,x=>x.IsCurrent);Assert.Single(docs,x=>x.DeletionPending&&!x.IsCurrent);Assert.Equal(Pdf("new current"),await (await c.GetAsync(Url+"/cv/download")).Content.ReadAsByteArrayAsync());
    }
    [Fact]
    public async Task ConcurrentUpdateDuringFileWrite_IsCaughtByEfTokenAndNewBytesAreRemoved()
    {
        using var f=new ProfileSqliteFixture(customize:services=>{
            services.RemoveAll<IProfileFileStore>();services.AddScoped<IProfileFileStore>(provider=>new RaceFileStore(
                ActivatorUtilities.CreateInstance<Wusool.Infrastructure.Profiles.PrivateProfileFileStore>(provider),async()=>{
                    using var scope=provider.GetRequiredService<IServiceScopeFactory>().CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var profile=await db.UserProfiles.SingleAsync();profile.Name="Concurrent update";profile.Version=Guid.NewGuid();await db.SaveChangesAsync();
                }));
        });using var c=await Login(f);var p=await Save(c,Payload());Assert.Equal(HttpStatusCode.PreconditionFailed,(await Upload(c,p.Headers.ETag!.Tag)).StatusCode);Assert.Empty(Directory.GetFiles(f.Root));
        var current=await (await c.GetAsync(Url)).Content.ReadFromJsonAsync<JsonElement>();Assert.Equal("Concurrent update",current.GetProperty("name").GetString());Assert.Equal(JsonValueKind.Null,current.GetProperty("cv").ValueKind);
    }
    [Fact]
    public async Task UnconfiguredPrivateStorage_StopsOnlyCvOperationWithoutFallback()
    {
        using var f=new ProfileSqliteFixture();using var c=await Login(f);var p=await Save(c,Payload());f.Factory.Services.GetRequiredService<IConfiguration>()["ProfileDocuments:RootPath"]="";
        Assert.Equal(HttpStatusCode.ServiceUnavailable,(await Upload(c,p.Headers.ETag!.Tag)).StatusCode);Assert.Empty(Directory.GetFiles(f.Root));Assert.Equal(p.Headers.ETag.Tag,(await c.GetAsync(Url)).Headers.ETag!.Tag);
    }
    private sealed class RaceFileStore(IProfileFileStore inner,Func<Task> race) : IProfileFileStore
    {
        public async Task<string> WriteAsync(byte[] bytes,CancellationToken ct){var key=await inner.WriteAsync(bytes,ct);await race();return key;}
        public Task<byte[]> ReadAsync(string key,CancellationToken ct)=>inner.ReadAsync(key,ct);
        public Task ConfirmAsync(string key,CancellationToken ct)=>inner.ConfirmAsync(key,ct);
        public Task DeleteAsync(string key,CancellationToken ct)=>inner.DeleteAsync(key,ct);
    }
}
