using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.SqlClient;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Catalog;
using Wusool.Domain.Schema.Profiles;
using Wusool.Domain.Profiles;
using System.Data.Common;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Application.Profiles;

namespace Wusool.IntegrationTests;

// Explicit opt-in only. Uses the existing approved identity, normal SQL Server
// mapping, and rollback-only writes. Does not claim authenticated UI acceptance.
public sealed class UserGroupOneLiveSqlTests
{
 [Fact]
 public async Task ApprovedUserFavorite_CommitsAndSurvivesNewContext_ThenRestoresOriginalState()
 {
  await using var db=Context();var owner=await Owner(db);
  var original=(await new UserPortal(db).FavoritesAsync(owner,default)).Where(x=>x.Kind=="organization").Select(x=>x.Id).ToHashSet();
  var id=await CatalogReader.Published(db).Where(b=>!original.Contains(b.OrganizationId)).Select(b=>b.OrganizationId).FirstAsync();
  try
  {
   await new UserPortal(db).SetFavoriteAsync(owner,"organization",id,true,default);
   await using var reloaded=Context();
   Assert.Contains(await new UserPortal(reloaded).FavoritesAsync(owner,default),x=>x.Kind=="organization"&&x.Id==id);
   await new UserPortal(reloaded).SetFavoriteAsync(owner,"organization",id,true,default);
   Assert.Single(await new UserPortal(reloaded).FavoritesAsync(owner,default),x=>x.Kind=="organization"&&x.Id==id);
  }
  finally
  {
   await using var cleanup=Context();await new UserPortal(cleanup).SetFavoriteAsync(owner,"organization",id,false,default);
   var restored=(await new UserPortal(cleanup).FavoritesAsync(owner,default)).Where(x=>x.Kind=="organization").Select(x=>x.Id).ToHashSet();
   Assert.True(original.SetEquals(restored));
  }
 }
 [Fact]
 public async Task RealApplication_AnonymousPreferenceAndProfileApisFailClosed()
 {
  await using(var db=Context()){await Owner(db);}
  var dir=new DirectoryInfo(AppContext.BaseDirectory);
  while(dir is not null&&!File.Exists(Path.Combine(dir.FullName,"src/Wusool.Web/Wusool.Web.csproj")))dir=dir.Parent;
  Assert.NotNull(dir);
  using var factory=new WebApplicationFactory<Program>().WithWebHostBuilder(builder=>builder.UseEnvironment("Development").UseContentRoot(Path.Combine(dir!.FullName,"src/Wusool.Web")));
  using var client=factory.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
  foreach(var path in new[]{"/api/users/me/display-preferences","/api/users/me/profile","/api/users/me/accessibility-preferences","/api/users/me/access-needs"})
  {
   Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
   using var response=await client.PutAsJsonAsync(path,new{language="ar",theme="dark"});
   Assert.Contains(response.StatusCode,new[]{HttpStatusCode.Unauthorized,HttpStatusCode.BadRequest});
  }
  using var scope=factory.Services.CreateScope();
  var live=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var owner=await Owner(live);
  var profiles=scope.ServiceProvider.GetRequiredService<IUserProfileService>();
  var current=await profiles.GetAsync(owner,default);Assert.NotNull(current);
  var stale=await Assert.ThrowsAsync<ProfileFailure>(()=>profiles.SaveAsync(owner,false,Guid.Empty,new Dictionary<string,string?>{{"name","Not persisted"}},default));Assert.Equal(412,stale.Status);
  var invalid=await Assert.ThrowsAsync<ProfileFailure>(()=>profiles.SaveAsync(owner,false,current.Version,new Dictionary<string,string?>{{"linkedinUrl","javascript:alert(1)"}},default));Assert.Equal(400,invalid.Status);
  var preferences=scope.ServiceProvider.GetRequiredService<IAccessibilityPreferences>();
  var invalidSize=await Assert.ThrowsAsync<Wusool.Application.Catalog.ResourceFailure>(()=>preferences.SaveAsync(owner,new("invalid",false,false,false,false),true,null,default));Assert.Equal(400,invalidSize.Status);
 }
 private sealed class Queries:DbCommandInterceptor
 {
  public int Count;
  public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default){Count++;return ValueTask.FromResult(result);}
 }
 private static WusoolDbContext Context(Queries? queries=null)
 {
  if(Environment.GetEnvironmentVariable("WUSOOL_GROUP1_LIVE_SQL")!="true")throw new InvalidOperationException("Explicit live SQL opt-in required");
  var config=new ConfigurationBuilder().AddUserSecrets("wusool-migration-foundation-web").Build();
  var cs=config.GetConnectionString("Wusool")??throw new InvalidOperationException("SQL configuration missing");
  var target=new SqlConnectionStringBuilder(cs);
  if(!target.IntegratedSecurity||target.InitialCatalog!="Wusool_Dev"||!new[]{"DESKTOP-D59CRII","localhost",".","(local)"}.Contains(target.DataSource,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("Unapproved target");
  var options=new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(cs);if(queries is not null)options.AddInterceptors(queries);
  return new(options.Options,new(true));
 }
 private static async Task<string> Owner(WusoolDbContext db)
 {
  await db.Database.OpenConnectionAsync();
  await using var guard=db.Database.GetDbConnection().CreateCommand();guard.CommandText="SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')),DB_NAME(),(SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)";
  await using(var r=await guard.ExecuteReaderAsync()){Assert.True(await r.ReadAsync());Assert.Equal("DESKTOP-D59CRII",r.GetString(0));Assert.Equal("Wusool_Dev",r.GetString(1));Assert.Equal(136,r.GetInt32(2));}
  var owner=await db.Users.AsNoTracking().Where(x=>x.NormalizedEmail=="TARIQBT9@GMAIL.COM"&&x.EmailConfirmed).Select(x=>x.Id).SingleAsync();
  Assert.True(await (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id where ur.UserId==owner&&role.Name=="User" select ur.UserId).AnyAsync());return owner;
 }
 [Fact]
 public async Task RealDashboardAndEagerProfileReads_AreBoundedAndUnicode()
 {
  var queries=new Queries();await using var db=Context(queries);var owner=await Owner(db);
  queries.Count=0;
  var profile=await db.UserProfiles.AsNoTracking().Include(x=>x.Career).SingleOrDefaultAsync(x=>x.UserId==owner);
  Assert.NotNull(profile);Assert.NotNull(profile.Career);Assert.Equal(1,queries.Count);
  queries.Count=0;
  var catalog=await new UserPortal(db).CatalogAsync(default);
  Assert.InRange(queries.Count,1,10);
  var json=System.Text.Json.JsonSerializer.Serialize(catalog);
  using(var document=System.Text.Json.JsonDocument.Parse(json))CheckText(document.RootElement);
  Assert.NotNull(await db.UserPreferences.AsNoTracking().Where(x=>x.UserId==owner).Select(x=>new{x.Language,x.Theme}).ToListAsync());
 }
 private static void CheckText(System.Text.Json.JsonElement node)
 {
  if(node.ValueKind==System.Text.Json.JsonValueKind.String){Assert.DoesNotContain("\u256a",node.GetString()!);Assert.DoesNotContain("\u2518",node.GetString()!);Assert.DoesNotContain("\ufffd",node.GetString()!);}
  else if(node.ValueKind==System.Text.Json.JsonValueKind.Array)foreach(var item in node.EnumerateArray())CheckText(item);
  else if(node.ValueKind==System.Text.Json.JsonValueKind.Object)foreach(var field in node.EnumerateObject())CheckText(field.Value);
 }
 [Fact]
 public async Task RealSqlPreferencesAndArabicProfile_RoundTripAndRejectStaleWrites_AllRolledBack()
 {
  await using var db=Context();var owner=await Owner(db);
  var original=await db.UserPreferences.AsNoTracking().SingleOrDefaultAsync(x=>x.UserId==owner);
  var originalName=await db.UserProfiles.AsNoTracking().Where(x=>x.UserId==owner).Select(x=>x.Name).SingleAsync();
  await using(var tx=await db.Database.BeginTransactionAsync())
  {
   var row=await db.UserPreferences.SingleOrDefaultAsync(x=>x.UserId==owner);
   if(row is null){row=new Wusool.Domain.Schema.Profiles.UserPreferences{UserId=owner,CreatedAt=DateTimeOffset.UtcNow};db.Add(row);}
   if(row.DisplayVersion is null){row.Language="en";row.Theme="system";row.DisplayVersion=Guid.NewGuid();row.UpdatedAt=DateTimeOffset.UtcNow;await db.SaveChangesAsync();}
   await using var stale=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(db.Database.GetDbConnection()).Options,new(true));
   await stale.Database.UseTransactionAsync(tx.GetDbTransaction());
   var staleRow=await stale.UserPreferences.SingleAsync(x=>x.UserId==row.UserId);
   row.Language="ar";row.Theme="dark";row.DisplayVersion=Guid.NewGuid();await db.SaveChangesAsync();
   var saved=await db.UserPreferences.AsNoTracking().SingleAsync(x=>x.UserId==row.UserId);Assert.Equal("ar",saved.Language);Assert.Equal("dark",saved.Theme);
   staleRow.Theme="light";staleRow.DisplayVersion=Guid.NewGuid();await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>stale.SaveChangesAsync());
   var access=row;
   access.Size="large";access.Contrast=true;access.Motion=true;access.Focus=true;access.Magnify=true;access.AccessibilityVersion=Guid.NewGuid();await db.SaveChangesAsync();
   Assert.True((await db.UserPreferences.AsNoTracking().SingleAsync(x=>x.UserId==owner)).Magnify);
   var profile=await db.UserProfiles.Include(x=>x.Career).SingleAsync(x=>x.UserId==owner);
   profile.Name="وصول — WUSOOL اختبار الترميز";profile.Version=Guid.NewGuid();await db.SaveChangesAsync();
   Assert.Equal(profile.Name,await db.UserProfiles.AsNoTracking().Where(x=>x.UserId==owner).Select(x=>x.Name).SingleAsync());
   await tx.RollbackAsync();
  }
  db.ChangeTracker.Clear();
  Assert.Equal(originalName,await db.UserProfiles.AsNoTracking().Where(x=>x.UserId==owner).Select(x=>x.Name).SingleAsync());
  var restored=await db.UserPreferences.AsNoTracking().SingleOrDefaultAsync(x=>x.UserId==owner);
  Assert.Equal(original?.DisplayVersion,restored?.DisplayVersion);Assert.Equal(original?.AccessibilityVersion,restored?.AccessibilityVersion);Assert.Equal(original?.Language,restored?.Language);Assert.Equal(original?.Theme,restored?.Theme);
 }
}
