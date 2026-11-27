using System.Collections.Concurrent;
using System.Data.Common;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wusool.Domain.Profiles;
using Wusool.Infrastructure.Persistence;
using Wusool.Tests;

namespace Wusool.IntegrationTests;

// Real relational EF/Identity tests, exclusively an isolated SQLite :memory: connection.
// No connection to Wusool_Dev; EnsureCreated below is guarded by exact provider/data source.
public sealed class ProfileSqliteFixture : IDisposable
{
    public readonly SqliteConnection Connection=new(new SqliteConnectionStringBuilder{DataSource="Wusool_ProfileTests_"+Guid.NewGuid().ToString("N"),Mode=SqliteOpenMode.Memory,Cache=SqliteCacheMode.Shared}.ToString());
    public readonly ProfileQueryCounter Queries=new();
    private readonly int? clientPort;
    private readonly AuthenticationWebFactory parent=new();
    public WebApplicationFactory<Program> Factory { get; }
    public string Root { get; }=Path.Combine(Path.GetTempPath(),"Wusool.ProfileTests."+Guid.NewGuid().ToString("N"));
    public ProfileSqliteFixture(bool browser=false,Action<IServiceCollection>? customize=null,bool registration=false,int? hostingPort=null,bool accounts=false,bool ai=false,string? sqlTestDatabase=null,SaveChangesInterceptor? fixtureJournal=null)
    {
        clientPort=browser||hostingPort.HasValue?hostingPort??7181:null;
        if(!OperatingSystem.IsWindows())throw new InvalidOperationException("Windows ACL verification is required for these private-storage tests.");
        Directory.CreateDirectory(Root);var sid=WindowsIdentity.GetCurrent().User!;var acl=new DirectorySecurity();acl.SetOwner(sid);acl.SetAccessRuleProtection(true,false);
        foreach(var allowed in new[]{sid,new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null)})acl.AddAccessRule(new FileSystemAccessRule(allowed,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
        new DirectoryInfo(Root).SetAccessControl(acl);
        if(sqlTestDatabase==null)Connection.Open();Connection.CreateFunction<byte[]?,int>("DATALENGTH",v=>v?.Length??0);Connection.CreateFunction<string?,int>("LEN",s=>s?.TrimEnd().Length??0);
        string? sqlTestConnection=null;
        if(sqlTestDatabase!=null){
            if(Environment.GetEnvironmentVariable("WUSOOL_FINAL_SQL_FIXTURES")!="DESKTOP-D59CRII/Wusool_Dev/isolated-test-only")throw new InvalidOperationException("Explicit isolated SQL approval gate required.");
            var solution=new DirectoryInfo(AppContext.BaseDirectory);while(solution!=null&&!File.Exists(Path.Combine(solution.FullName,"Wusool.slnx")))solution=solution.Parent;
            using var journal=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(solution!.FullName,Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="cross-role"?"compatibility/cross-role-sql/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="booking-e2e"?"artifacts/e2e-booking-google-tracking/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="outdoor"?"compatibility/outdoor-tracking/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="ai-final"?"compatibility/ai-runtime-final/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="public"?"compatibility/public-razor-mvc/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="admin-11"?"compatibility/admin-11-closure/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="admin-29"?"compatibility/admin-29-closure/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="admin-razor"?"compatibility/admin-razor-mvc/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="vacancy-capacity"?"compatibility/vacancy-capacity/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="organization-two-workflows"?"compatibility/organization-two-workflows/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="organization-closure"?"compatibility/organization-closure/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="organization"?"compatibility/organization-razor-mvc/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="razor-prg"?"compatibility/user-razor-mvc/prg-sql/database-journal.json":Environment.GetEnvironmentVariable("WUSOOL_USER_SQL_EVIDENCE")=="razor"?"compatibility/user-razor-mvc/database-journal.json":"compatibility/user-portal-final/database-journal.json")));
            if(!journal.RootElement.GetProperty("Ready").GetBoolean()||journal.RootElement.GetProperty("TemporaryDatabase").GetString()!=sqlTestDatabase||!System.Text.RegularExpressions.Regex.IsMatch(sqlTestDatabase,"^Wusool_UserPortal_Test_[a-f0-9]{32}$"))throw new InvalidOperationException("Exact restored TEST database required.");
            var config=new ConfigurationBuilder().AddUserSecrets<Program>().Build();var parsed=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(config.GetConnectionString("Wusool"));
            if(parsed.InitialCatalog!="Wusool_Dev"||!parsed.IntegratedSecurity||!new[]{".","DESKTOP-D59CRII","localhost","(local)"}.Contains(parsed.DataSource,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("Development connection differs.");
            parsed.InitialCatalog=sqlTestDatabase;parsed.ApplicationName="Wusool.UserPortal.TEST-ONLY";sqlTestConnection=parsed.ConnectionString;
            using var connection=new Microsoft.Data.SqlClient.SqlConnection(sqlTestConnection);connection.Open();UserPortalFinalDatabase.Guard(connection,sqlTestDatabase).GetAwaiter().GetResult();
        }
        Factory=parent.WithWebHostBuilder(builder=>{
            if(browser||registration||accounts)builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{
                ["ConnectionStrings:Wusool"]=sqlTestConnection??"ISOLATED_SQLITE_NOT_SQL_SERVER",["ProfileDocuments:RootPath"]=Root,
                ["Stripe:Enabled"]="false", // Startup plan seeding must not depend on developer secrets or run before EnsureCreated.
                ["Authentication:EmailOtpEnabled"]="false", // Legacy tests exercise the preserved authenticator policy; email mode has separate coverage.
                  ["DatabaseArchitecture:Use136Compatibility"]="false", // Existing isolated fixture has legacy tables, not SQL Server views/CUD procedures.
                ["VisitorLoginIntegration:Enabled"]=browser?"true":"false",["VisitorLoginIntegration:DataProtectionKeyPath"]="",["https_port"]=hostingPort?.ToString(System.Globalization.CultureInfo.InvariantCulture)??(browser?"7181":"443"),
                ["AccountIntegration:Enabled"]=accounts?"true":"false",
                ["Localization:Provider"]="Disabled",["Ollama:Enabled"]=ai?"true":"false",["UserRegistrationIntegration:Enabled"]=registration?"true":"false"
            }));
            builder.ConfigureTestServices(s=>{
                s.RemoveAll<Consolidation136Settings>();s.AddSingleton(new Consolidation136Settings(false));
                s.RemoveAll<Wusool.Web.Authentication.IAccountSessionRegistry>();
                s.AddScoped<Wusool.Web.Authentication.IAccountSessionRegistry,Wusool.Web.Authentication.SqlAccountSessionRegistry>();
                s.RemoveAll<Wusool.Web.Configuration.IPortalMaintenance>();
                s.AddScoped<Wusool.Web.Configuration.IPortalMaintenance,Wusool.Web.Configuration.SqlPortalMaintenance>();
                s.RemoveAll<Wusool.Web.Authentication.IAuthenticationTelemetry>();
                s.AddScoped<Wusool.Web.Authentication.IAuthenticationTelemetry,Wusool.Web.Authentication.AuthenticationTelemetry>();
                s.RemoveAll<WusoolDbContext>();s.RemoveAll<DbContextOptions<WusoolDbContext>>();s.RemoveAll<DbContextOptions>();s.RemoveAll<IDbContextOptionsConfiguration<WusoolDbContext>>();
                s.AddDbContext<WusoolDbContext>(o=>{
                    if(sqlTestConnection!=null){o.UseSqlServer(sqlTestConnection).AddInterceptors(Queries);if(fixtureJournal!=null)o.AddInterceptors(fixtureJournal);return;}
                    var isolated=new SqliteConnection(Connection.ConnectionString);isolated.CreateFunction<byte[]?,int>("DATALENGTH",v=>v?.Length??0);isolated.CreateFunction<string?,int>("LEN",v=>v?.TrimEnd().Length??0);
                    o.UseSqlite(isolated,contextOwnsConnection:true).ReplaceService<IModelCustomizer,ProfileSqliteModel>().AddInterceptors(Queries);
                });
                s.RemoveAll<IUserStore<IdentityUser>>();s.RemoveAll<IRoleStore<IdentityRole>>();
                s.AddScoped<IUserStore<IdentityUser>,UserStore<IdentityUser,IdentityRole,WusoolDbContext>>();s.AddScoped<IRoleStore<IdentityRole>,RoleStore<IdentityRole,WusoolDbContext>>();
                // Relational fixture: restore the real SQL-backed membership service.
                s.RemoveAll<Wusool.Application.Catalog.IOrganizationAccess>();s.AddScoped<Wusool.Application.Catalog.IOrganizationAccess,Wusool.Infrastructure.Catalog.OrganizationAccess>();
                customize?.Invoke(s);
            });
        });
        if(browser||hostingPort.HasValue)Factory.UseKestrel(o=>o.ListenLocalhost(hostingPort??7181,l=>l.UseHttps()));
        using var scope=Factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
        var selected=new SqliteConnectionStringBuilder(Connection.ConnectionString);
        if(sqlTestConnection!=null){if(db.Database.ProviderName!="Microsoft.EntityFrameworkCore.SqlServer"||new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(db.Database.GetConnectionString()).InitialCatalog!=sqlTestDatabase)throw new InvalidOperationException("TEST SQL provider guard failed.");return;}
        if(db.Database.ProviderName!="Microsoft.EntityFrameworkCore.Sqlite"||selected.Mode!=SqliteOpenMode.Memory||selected.Cache!=SqliteCacheMode.Shared||!selected.DataSource.StartsWith("Wusool_ProfileTests_",StringComparison.Ordinal))throw new InvalidOperationException("Isolated test provider guard failed.");
        db.Database.EnsureCreated();
    }
    public HttpClient Client()=>Factory.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri(clientPort is int port?"https://localhost:"+port:"https://localhost"),AllowAutoRedirect=false,HandleCookies=true});
    public async Task<AuthenticationWebFactory.TestAccount> Account(string role="User",bool confirmed=false)
    {
        using var scope=Factory.Services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        if(!await roles.RoleExistsAsync(role))Assert.True((await roles.CreateAsync(new(role))).Succeeded);
        var email="profile-"+Guid.NewGuid().ToString("N")+"@example.invalid";var password="Aa1_"+Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var user=new IdentityUser{UserName=email,Email=email,EmailConfirmed=confirmed};Assert.True((await users.CreateAsync(user,password)).Succeeded);Assert.True((await users.AddToRoleAsync(user,role)).Succeeded);return new(user.Id,email,password);
    }
    // A production-shaped Admin: confirmed email, enrolled authenticator and every Admin permission.
    // LoginAsync(...,"Admin") then signs in with TOTP and step-up automatically.
    public async Task<AuthenticationWebFactory.TestAccount> AdminAccount()
    {
        var account=await Account("Admin",confirmed:true);
        using var scope=Factory.Services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=(await users.FindByIdAsync(account.Id))!;
        Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);var key=(await users.GetAuthenticatorKeyAsync(user))!;Assert.True((await users.SetTwoFactorEnabledAsync(user,true)).Succeeded);
        var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var role=await db.Roles.SingleAsync(r=>r.Name=="Admin");
        foreach(var code in Wusool.Web.Authentication.AdminPermissions.Codes){var p=await db.PermissionDefinitions.SingleOrDefaultAsync(p=>p.Code==code);if(p==null){p=new(){Code=code};db.Add(p);}if(!await db.RolePermissions.AnyAsync(r=>r.RoleId==role.Id&&r.PermissionId==p.Id))db.Add(new Wusool.Domain.Schema.Security.RolePermission{RoleId=role.Id,PermissionId=p.Id});}
        await db.SaveChangesAsync();AuthenticationWebFactory.AdminAuthenticatorKeys[account.Email]=key;return account;
    }
    public void Dispose()
    {
        Factory.Dispose();parent.Dispose();Connection.Dispose();
        var expected=Path.GetFullPath(Path.GetTempPath());if(!Path.GetFullPath(Root).StartsWith(expected,StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(Root).StartsWith("Wusool.ProfileTests.",StringComparison.Ordinal))throw new InvalidOperationException("Test cleanup boundary failed.");
        foreach(var file in Directory.GetFiles(Root)){if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Unexpected test storage link.");File.SetAttributes(file,FileAttributes.Normal);File.Delete(file);}Directory.Delete(Root,false);
    }
}
public sealed class ProfileSqliteModel(ModelCustomizerDependencies dependencies) : RelationalModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder,DbContext context)
    {
        base.Customize(modelBuilder,context);
        // SQLite stores decimals as TEXT by default; use numeric affinity for coordinate range CHECKs.
        // The production SQL Server model retains decimal(10,7) and is verified separately.
        modelBuilder.Entity<Wusool.Domain.Catalog.Branch>().Property(x=>x.Latitude).HasConversion<double?>().HasColumnType("REAL");
        modelBuilder.Entity<Wusool.Domain.Catalog.Branch>().Property(x=>x.Longitude).HasConversion<double?>().HasColumnType("REAL");
          modelBuilder.Entity<Wusool.Domain.Bookings.OutdoorTrackingSession>().Property(x=>x.Latitude).HasConversion<double?>().HasColumnType("REAL");
          modelBuilder.Entity<Wusool.Domain.Bookings.OutdoorTrackingSession>().Property(x=>x.Longitude).HasConversion<double?>().HasColumnType("REAL");
        modelBuilder.Entity<Wusool.Domain.Communication.SupportRequest>().ToTable(t=>t.HasCheckConstraint("CK_SupportRequests_Priority","[Priority] IS NULL OR [Priority] IN ('Low','Medium','High','Urgent')"));
        modelBuilder.Entity<IdentityUser>().Property(x=>x.LockoutEnd).HasConversion(v=>v.HasValue?(long?)v.Value.UtcTicks:null,v=>v.HasValue?new DateTimeOffset(v.Value,TimeSpan.Zero):null);
        foreach(var p in typeof(UserCareerProfile).GetProperties().Where(p=>p.Name!="UserId"))modelBuilder.Entity<UserCareerProfile>().Property(p.Name).HasColumnType("TEXT");
        // SQLite cannot order DateTimeOffset. Test-only UTC tick conversion for the
        // new resources; SQL Server retains native datetimeoffset in production.
        var phase6Types=modelBuilder.Model.GetEntityTypes().Where(e=>!e.IsOwned()&&e.ClrType.Namespace?.StartsWith("Wusool.Domain",StringComparison.Ordinal)==true).Select(e=>e.ClrType).Distinct().ToArray();
        foreach(var type in phase6Types)
        foreach(var property in type.GetProperties())
        {
            if(property.PropertyType==typeof(DateTimeOffset))modelBuilder.Entity(type).Property<DateTimeOffset>(property.Name).HasConversion(v=>v.UtcTicks,v=>new DateTimeOffset(v,TimeSpan.Zero));
            if(property.PropertyType==typeof(DateTimeOffset?))modelBuilder.Entity(type).Property<DateTimeOffset?>(property.Name).HasConversion(v=>v.HasValue?(long?)v.Value.UtcTicks:null,v=>v.HasValue?new DateTimeOffset(v.Value,TimeSpan.Zero):null);
        }
        modelBuilder.Entity<Wusool.Domain.Communication.OrganizationNotification>().Property(p=>p.CreatedAt).HasConversion(v=>v.UtcTicks,v=>new DateTimeOffset(v,TimeSpan.Zero));
        modelBuilder.Entity<Wusool.Domain.Bookings.BookingProposal>().Property(p=>p.CreatedAt).HasConversion(v=>v.UtcTicks,v=>new DateTimeOffset(v,TimeSpan.Zero));
        modelBuilder.Entity<Wusool.Domain.Bookings.BookingProposal>().Property(p=>p.ExpiresAt).HasConversion(v=>v.UtcTicks,v=>new DateTimeOffset(v,TimeSpan.Zero));
    }
}
public sealed class ProfileQueryCounter : DbCommandInterceptor
{
    public ConcurrentQueue<string> Commands { get; }=new();
    public void Reset(){while(Commands.TryDequeue(out _)){};}
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken ct=default){Commands.Enqueue(command.CommandText);return base.ReaderExecutingAsync(command,data,result,ct);}
}
