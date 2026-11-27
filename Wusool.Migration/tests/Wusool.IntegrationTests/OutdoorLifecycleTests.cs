using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Domain.Bookings;
using Wusool.Infrastructure.Persistence;
namespace Wusool.IntegrationTests;

// Real HTTP/Identity/SignalR and relational control workflow, with NO GPS observations.
// This is not physical GPS acceptance and never writes to Wusool_Dev.
public sealed class OutdoorLifecycleTests
{
 [P0LiveSqlFact] public async Task ExistingSqlTrackingStore_ConstraintsAndConcurrency_ReadOnly()
 {
  const string connection="Server=DESKTOP-D59CRII;Database=Wusool_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=Wusool.Outdoor.ReadOnlyVerification";
  await using var db=new WusoolDbContext(new DbContextOptionsBuilder<WusoolDbContext>().UseSqlServer(connection).Options,new Consolidation136Settings(true));
  await db.Database.OpenConnectionAsync();await UserPortalFinalDatabase.Guard((Microsoft.Data.SqlClient.SqlConnection)db.Database.GetDbConnection(),"Wusool_Dev");
  Assert.True(db.Uses136Compatibility);Assert.True(db.Model.FindEntityType(typeof(OutdoorTrackingSession))!.FindProperty("Version")!.IsConcurrencyToken);
  var count=await db.Set<OutdoorTrackingSession>().AsNoTracking().CountAsync();
  await using var cmd=db.Database.GetDbConnection().CreateCommand();cmd.CommandText="SELECT (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0), (SELECT COUNT(*) FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID('dbo.OutdoorTrackingSessions') AND is_disabled=0 AND is_not_trusted=0), (SELECT COUNT(*) FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID('dbo.OutdoorTrackingSessions') AND name='CK_OutdoorTracking_Position' AND is_disabled=0 AND is_not_trusted=0), (SELECT COUNT(*) FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1), (SELECT COUNT(*) FROM sys.check_constraints WHERE is_disabled=1 OR is_not_trusted=1)";
  await using(var r=await cmd.ExecuteReaderAsync()){Assert.True(await r.ReadAsync());Assert.Equal(136,r.GetInt32(0));Assert.Equal(3,r.GetInt32(1));Assert.Equal(1,r.GetInt32(2));Assert.Equal(0,r.GetInt32(3));Assert.Equal(0,r.GetInt32(4));}
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;
  await File.WriteAllTextAsync(Path.Combine(root!.FullName,"compatibility/outdoor-tracking/live-sql-readonly.json"),JsonSerializer.Serialize(new{passed=true,database="Wusool_Dev",physicalTables=136,trackingRows=count,trustedTrackingForeignKeys=3,trustedPositionConstraint=true,allDatabaseConstraintsTrusted=true,efSqlServer=true,optimisticConcurrency=true,writesPerformed=false,physicalGpsVerified=false},new JsonSerializerOptions{WriteIndented=true}));
 }

 [Fact] public async Task StopRestartArrival_BroadcastOpaqueEvents_WithoutInventingGps()
 {
  using var f=new ProfileSqliteFixture(hostingPort:7268,accounts:true);
  var ids=await UserPortalSqlIntegrationTests.Catalog(f);var user=await f.Account();var stranger=await f.Account();Guid booking;
  using(var scope=f.Factory.Services.CreateScope())
  {
   var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();var now=DateTimeOffset.UtcNow;
   var b=new Booking{Id=Guid.NewGuid(),UserId=user.Id,OrganizationId=ids.org,BranchId=ids.branch,ServiceId=ids.service,CommandId=Guid.NewGuid(),RequestHash=new byte[32],Reference="TEST-LIFECYCLE-"+Guid.NewGuid().ToString("N"),Status="confirmed",JourneyState="on-the-way",Version=Guid.NewGuid(),Revision=1,Date=DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(now,"Asia/Amman").DateTime),Time="09:00",StartsAt=now.AddMinutes(10),EndsAt=now.AddMinutes(40),DurationMinutes=30};
   db.Add(b);await db.SaveChangesAsync();booking=b.Id;
  }
  var root=new DirectoryInfo(AppContext.BaseDirectory);while(root!=null&&!File.Exists(Path.Combine(root.FullName,"Wusool.slnx")))root=root.Parent;
  var start=new ProcessStartInfo("node"){WorkingDirectory=root!.FullName,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("compatibility/outdoor-tracking/lifecycle.cjs");
  using var p=Process.Start(start)!;await p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{booking,user=new{email=user.Email,password=user.Password},stranger=new{email=stranger.Email,password=stranger.Password}}));p.StandardInput.Close();var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(90));
  try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited){p.Kill(true);await p.WaitForExitAsync();}}_=await stdout;_=await stderr;Assert.True(p.ExitCode==0,"See sanitized outdoor lifecycle-results.json.");
  using var verify=f.Factory.Services.CreateScope();var context=verify.ServiceProvider.GetRequiredService<WusoolDbContext>();var rows=await context.Set<OutdoorTrackingSession>().AsNoTracking().Where(x=>x.BookingId==booking).OrderBy(x=>x.StartedAt).ToListAsync();Assert.Equal(2,rows.Count);Assert.Equal("stopped",rows[0].State);Assert.Equal("arrived",rows[1].State);Assert.All(rows,x=>{Assert.Null(x.Latitude);Assert.Null(x.Longitude);Assert.Null(x.ObservedAt);Assert.Null(x.ReceivedAt);});
  var stored=await context.Set<Booking>().AsNoTracking().SingleAsync(x=>x.Id==booking);Assert.Equal("arrived",stored.JourneyState);Assert.Equal("confirmed",stored.Status);Assert.Null(stored.VerifiedAt);Assert.Null(stored.PassUsedAt);
 }
}
