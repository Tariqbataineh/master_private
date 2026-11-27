using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Infrastructure.Catalog;
using Wusool.Web.Authentication;

namespace Wusool.Web.Controllers.Api;

[Authorize(Roles="Admin"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AdminBookingActivationController(BulkBookingActivation service,IDataProtectionProvider protection,TimeProvider clock,IConfiguration config):Controller
{
 private readonly IDataProtector protector=protection.CreateProtector("Wusool.Admin.BookingActivation.v1");
 private string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Admin identity required.");
 private string Session=>User.FindFirstValue(BoundAccountSession.IdClaim)??throw new ResourceFailure(401,"UNAUTHENTICATED","SQL-bound Admin session required.");
 private sealed record Ticket(string Actor,string Session,Guid Command,string Scope,string Fingerprint,bool BookingOnlyGrant,long Expires);
 [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
 public sealed record ApplyInput(string Token,bool ConfirmHours,bool ConfirmExistingServiceValues,bool ConfirmBookingOnlyGrant=false);
 private async Task<IActionResult> Run(Func<Task<IActionResult>> fn)
 {
  try{return await fn();}
  catch(ResourceFailure e){return StatusCode(e.Status,new{code=e.Code,message=e.Message});}
  catch(DbUpdateConcurrencyException){return StatusCode(412,new{code="STALE_BATCH",message="Data changed; preview again. Nothing was applied."});}
  catch(Exception e)when(e is SqlException or DbUpdateException or IOException){return StatusCode(503,new{code="STORAGE_UNAVAILABLE",message="Activation was not confirmed. Reload the preview to verify SQL state before retrying."});}
 }
 [HttpGet("/api/admin/booking-activation/preview")]
 public Task<IActionResult> Preview([FromQuery]string scope="all",[FromQuery]bool bookingOnlyGrant=false,CancellationToken ct=default)=>Run(async()=>{
  if(!ModelState.IsValid||Request.Query.Any(q=>q.Key is not("scope" or "bookingOnlyGrant")||q.Value.Count!=1))throw new ResourceFailure(400,"VALIDATION_ERROR","Only scope and bookingOnlyGrant selectors are supported.");
  var result=await service.PreviewAsync(scope,ct,bookingOnlyGrant);
  var token=protector.Protect(JsonSerializer.Serialize(new Ticket(Actor,Session,Guid.NewGuid(),scope,result.Fingerprint,bookingOnlyGrant,clock.GetUtcNow().AddMinutes(10).ToUnixTimeSeconds())));
  return Ok(new{preview=result,token,hours=new{timeZone="Asia/Amman",openDays="Sunday–Thursday",openTime="09:00",closeTime="17:00",closedDays="Friday–Saturday"}});
 });
 [HttpPost("/api/admin/booking-activation/apply"),RequestSizeLimit(8192)]
 public Task<IActionResult> Apply([FromBody]ApplyInput? input,CancellationToken ct)=>Run(async()=>{
  if(!ModelState.IsValid||Request.Query.Count!=0||input is null||string.IsNullOrWhiteSpace(input.Token)||!input.ConfirmHours||!input.ConfirmExistingServiceValues)throw new ResourceFailure(400,"CONFIRMATION_REQUIRED","Preview and explicitly confirm hours and existing service values.");
  Ticket? ticket=null;
  try{ticket=JsonSerializer.Deserialize<Ticket>(protector.Unprotect(input.Token));}catch(Exception e)when(e is CryptographicException or JsonException or FormatException){ }
  if(ticket is null||ticket.Actor!=Actor||ticket.Session!=Session||ticket.Expires<clock.GetUtcNow().ToUnixTimeSeconds())throw new ResourceFailure(412,"PREVIEW_EXPIRED","Preview expired or belongs to another session. Preview again.");
  if(ticket.BookingOnlyGrant!=input.ConfirmBookingOnlyGrant)throw new ResourceFailure(400,"CONFIRMATION_REQUIRED","The booking-only grant choice must match the reviewed preview.");
  var result=await service.ApplyAsync(Actor,ticket.Command,ticket.Scope,ticket.Fingerprint,VerifyBackup,ct,ticket.BookingOnlyGrant);
  return Ok(new{applied=true,branches=result.Branches,services=result.Services,schedules=result.Schedules,reusedSchedules=result.ReusedSchedules,grants=result.Grants,backupVerified=true,persistenceVerified=true});
 });
 private async Task VerifyBackup(CancellationToken ct)
 {
  var cs=config.GetConnectionString("Wusool")??throw new ResourceFailure(503,"BACKUP_UNAVAILABLE","SQL configuration unavailable; no changes applied.");
  var target=new SqlConnectionStringBuilder(cs);
  if(target.InitialCatalog!="Wusool_Dev"||!target.IntegratedSecurity)throw new ResourceFailure(503,"BACKUP_UNAVAILABLE","This operation is restricted to the approved Wusool_Dev SQL target.");
  try
  {
   var db=HttpContext.RequestServices.GetRequiredService<Wusool.Infrastructure.Persistence.WusoolDbContext>();
   var actual=await db.Database.SqlQueryRaw<BackupTarget>("SELECT CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')) AS MachineName, DB_NAME() AS DatabaseName, (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0) AS TableCount, CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath')) AS BackupPath").SingleAsync(ct);
   if(actual.MachineName!="DESKTOP-D59CRII"||actual.DatabaseName!="Wusool_Dev"||actual.TableCount is not(136 or 137)||actual.BackupPath==null||!Path.IsPathFullyQualified(actual.BackupPath))throw new ResourceFailure(503,"BACKUP_UNAVAILABLE","Approved SQL target/backup directory could not be verified; no changes applied.");
   var path=Path.Combine(actual.BackupPath,$"Wusool_Dev_bulk_booking_{Guid.NewGuid():N}.bak");
   var timeout=db.Database.GetCommandTimeout();
   try{db.Database.SetCommandTimeout(180);await db.Database.ExecuteSqlInterpolatedAsync($"BACKUP DATABASE [Wusool_Dev] TO DISK={path} WITH COPY_ONLY,CHECKSUM,INIT; RESTORE VERIFYONLY FROM DISK={path} WITH CHECKSUM;",ct);}
   finally{db.Database.SetCommandTimeout(timeout);}

  }
  catch(SqlException){throw new ResourceFailure(503,"BACKUP_UNAVAILABLE","Fresh SQL backup/checksum verification failed. No activation changes were applied.");}
 }
 public sealed class BackupTarget
 {
  public string MachineName {get;set;}="";
  public string DatabaseName {get;set;}="";
  public int TableCount {get;set;}
  public string? BackupPath {get;set;}
 }

}
