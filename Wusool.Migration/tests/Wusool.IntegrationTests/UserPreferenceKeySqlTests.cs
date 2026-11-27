using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Schema.Profiles;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static Wusool.Tests.AuthenticationWebFactory;
namespace Wusool.IntegrationTests;
public sealed class UserPreferenceKeySqlTests
{
 [UserFinalSqlFact]public async Task FullIdentityIdLength_PersistsSelections_AndCleansExactSqlRecords(){
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;var folder=Path.Combine(root!.FullName,"compatibility/user-portal-final");using var prep=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(folder,"database-journal.json")));var name=prep.RootElement.GetProperty("TemporaryDatabase").GetString()!;foreach(var file in Directory.GetFiles(folder,"fixtures-*.json")){using var j=JsonDocument.Parse(await File.ReadAllTextAsync(file));Assert.True(j.RootElement.GetProperty("cleanupSucceeded").GetBoolean());}
  var cfg=new ConfigurationBuilder().AddUserSecrets<Program>().Build();var cs=new SqlConnectionStringBuilder(cfg.GetConnectionString("Wusool"));Assert.Equal("Wusool_Dev",cs.InitialCatalog);cs.InitialCatalog=name;await using var sql=new SqlConnection(cs.ConnectionString);await sql.OpenAsync();await UserPortalFinalDatabase.Guard(sql,name);var ledger=new SqlFixtureLedger(Path.Combine(folder,"fixtures-"+Guid.NewGuid().ToString("N")+".json"));await ledger.Initialize(sql);ProfileSqliteFixture? f=null;
  try{f=new ProfileSqliteFixture(accounts:true,sqlTestDatabase:name,fixtureJournal:ledger);var id=Guid.NewGuid().ToString("N").PadRight(450,'x');var email="key-test-"+Guid.NewGuid().ToString("N")+"@example.invalid";var password="Aa1_"+Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
   using(var scope=f.Factory.Services.CreateScope()){
    var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=new IdentityUser{Id=id,Email=email,UserName=email};Assert.True((await users.CreateAsync(user,password)).Succeeded);
    // This is an EF/SQL key boundary test, not a role-login test. Do not alter Identity's existing role key layout.
    var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();db.Add(new UserPreferences{UserId=id,GuidanceMethod="text",NeedsVersion=Guid.NewGuid(),CreatedAt=DateTimeOffset.UtcNow,UpdatedAt=DateTimeOffset.UtcNow});db.AddRange(new UserAccessNeedSelection{UserId=id,Kind="need",Code="staff-assistance"},new UserAccessNeedSelection{UserId=id,Kind="route",Code="prefer-elevator"});await db.SaveChangesAsync();Assert.Equal(2,await db.Set<UserAccessNeedSelection>().AsNoTracking().CountAsync(x=>x.UserId==id));
   }
  }finally{try{f?.Dispose();}finally{await ledger.Cleanup(sql);}}
  await File.WriteAllTextAsync(Path.Combine(folder,"long-identity-key-sql.json"),JsonSerializer.Serialize(new{database=name,identityIdLength=450,realIdentityManager=true,sqlPreferenceWrite=true,authenticatedApiTest=false,cleanupSucceeded=ledger.CleanupSucceeded}));
 }
}
