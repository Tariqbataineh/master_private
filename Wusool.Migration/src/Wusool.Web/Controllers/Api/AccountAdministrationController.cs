using System.ComponentModel.DataAnnotations;
using System.Data.Common;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.Controllers.Api;

[Authorize(Roles="Admin"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AccountAdministrationController(IConfiguration config):ApiControllerBase
{
 private WusoolDbContext Db=>HttpContext.RequestServices.GetRequiredService<WusoolDbContext>();
 private UserManager<IdentityUser> Users=>HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
 private async Task<IActionResult> Run(Func<Task<IActionResult>> action){if(string.IsNullOrWhiteSpace(config.GetConnectionString("Wusool")))return StatusCode(503);try{return await action();}catch(Wusool.Application.Catalog.ResourceFailure e){return new ObjectResult(new ProblemDetails{Status=e.Status,Title=e.Message,Extensions={["code"]=e.Code}}){StatusCode=e.Status};}catch(Exception e)when(e is DbException or DbUpdateException){return StatusCode(503);}}
 [HttpGet("/api/admin/accounts")]
 public Task<IActionResult> List([FromQuery,Range(1,1000)]int page=1,CancellationToken ct=default,[FromQuery]string? search=null,[FromQuery]string? state=null)=>Run(async()=>{
  if(page is <1 or >1000 || search?.Length>200 || state is not(null or "" or "locked" or "unlocked"))return BadRequest();
  var now=DateTimeOffset.UtcNow;
  var query=Db.Users.AsNoTracking();
  if(!string.IsNullOrWhiteSpace(search)){var term=search.Trim();query=query.Where(u=>((u.Email??"")+" "+(Db.UserProfiles.Where(p=>p.UserId==u.Id).Select(p=>p.Name).FirstOrDefault()??"")+" "+(Db.UserProfiles.Where(p=>p.UserId==u.Id).Select(p=>p.Career.City).FirstOrDefault()??"")).Contains(term));}
  if(state=="locked")query=query.Where(u=>u.LockoutEnabled&&u.LockoutEnd!=null&&u.LockoutEnd>now);
  if(state=="unlocked")query=query.Where(u=>!u.LockoutEnabled||u.LockoutEnd==null||u.LockoutEnd<=now);
  var total=await query.CountAsync(ct);
  var accountIds = query.Select(u => u.Id);
  var overview = new
  {
   locked = await query.CountAsync(u => u.LockoutEnabled && u.LockoutEnd != null && u.LockoutEnd > now, ct),
   tickets = await Db.Set<Wusool.Domain.Communication.SupportRequest>().CountAsync(s => accountIds.Contains(s.RequesterId), ct),
   reviews = await Db.VisitReviews.CountAsync(r => !r.IsDeleted && accountIds.Contains(r.UserId), ct)
  };
  var accounts=await query.OrderBy(u=>u.Id).Skip((page-1)*100).Take(100).Select(u=>new{u.Id,u.Email,u.EmailConfirmed,locked=u.LockoutEnabled&&u.LockoutEnd!=null&&u.LockoutEnd>now,version=u.ConcurrencyStamp,
   profile=Db.UserProfiles.Where(p=>p.UserId==u.Id).Select(p=>new{p.Name,city=p.Career.City}).FirstOrDefault(),supportCount=Db.Set<Wusool.Domain.Communication.SupportRequest>().Count(s=>s.RequesterId==u.Id),reviewCount=Db.VisitReviews.Count(r=>r.UserId==u.Id&&!r.IsDeleted),
   roles=(from ur in Db.UserRoles join r in Db.Roles on ur.RoleId equals r.Id where ur.UserId==u.Id select r.Name).ToArray()}).ToListAsync(ct);
  var invited=await HttpContext.RequestServices.GetRequiredService<Wusool.Infrastructure.Profiles.AdminUserInvitations>().States(accounts.Select(x=>x.Id),ct);
  return Ok(new{items=accounts.Select(x=>new{x.Id,x.Email,x.EmailConfirmed,x.locked,x.version,x.profile,x.supportCount,x.reviewCount,x.roles,invitation=invited.TryGetValue(x.Id,out var st)?st:null}),page,total,pageSize=100,overview});
 });
 // Admin-created visitor account: no password or role until the person verifies the email,
 // chooses a private password and accepts the terms (see AdminUserInvitations).
 [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
 public sealed record InviteRequest([Required,MaxLength(80)]string Name,[Required,MaxLength(254)]string Email,[Required,MaxLength(24)]string Phone,[MaxLength(80)]string? City,[Required,MaxLength(2000)]string Reason);
 [HttpPost("/api/admin/accounts"),RequestSizeLimit(16384)]
 public Task<IActionResult> Invite(InviteRequest input,CancellationToken ct)=>Run(async()=>{
  var result=await HttpContext.RequestServices.GetRequiredService<Wusool.Infrastructure.Profiles.AdminUserInvitations>()
   .Invite(User.FindFirstValue(ClaimTypes.NameIdentifier)!,input.Name,input.Email,input.Phone,input.City,input.Reason,ct);
  return StatusCode(201,new{result.UserId,result.Email,emailSent=result.EmailSent,state=result.EmailSent?"confirmation-smtp-accepted":"confirmation-unconfirmed"});
 });
 [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
 public sealed record LockRequest([Required] string Version,bool Locked,[Required,MaxLength(2000)]string Reason);
 [HttpPost("/api/admin/accounts/{id}/lock")]
 public Task<IActionResult> Lock(string id,LockRequest input,CancellationToken ct)=>Run(async()=>{
  await using var tx=await Db.Database.BeginTransactionAsync(ct);var user=await Users.FindByIdAsync(id);if(user is null)return NotFound();
  if(user.Id==User.FindFirstValue(ClaimTypes.NameIdentifier)||await Users.IsInRoleAsync(user,"Admin"))return Forbid();
  if(user.ConcurrencyStamp!=input.Version)return StatusCode(412);
  if(!(await Users.SetLockoutEnabledAsync(user,true)).Succeeded||!(await Users.SetLockoutEndDateAsync(user,input.Locked?DateTimeOffset.MaxValue:null)).Succeeded||!(await Users.UpdateSecurityStampAsync(user)).Succeeded)return Conflict();
  Db.Add(new Wusool.Domain.Communication.AuditEvent{Id=Guid.NewGuid(),ActorId=User.FindFirstValue(ClaimTypes.NameIdentifier)!,Action=input.Locked?"lock-identity-account":"unlock-identity-account",ResourceType="identity-account",ResourceId=id,Reason=input.Reason,OccurredAt=DateTimeOffset.UtcNow});
  await Db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(new{version=user.ConcurrencyStamp});
 });
 [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]public sealed record SessionRequest([Required]string Version,[Required,MaxLength(2000)]string Reason);
 [HttpPost("/api/admin/accounts/{id}/revoke-sessions")]
 public Task<IActionResult> Revoke(string id,SessionRequest input,CancellationToken ct)=>Run(async()=>{await using var tx=await Db.Database.BeginTransactionAsync(ct);var user=await Users.FindByIdAsync(id);if(user is null)return NotFound();if(user.Id==User.FindFirstValue(ClaimTypes.NameIdentifier)||await Users.IsInRoleAsync(user,"Admin"))return Forbid();if(user.ConcurrencyStamp!=input.Version)return StatusCode(412);if(!(await Users.UpdateSecurityStampAsync(user)).Succeeded)return Conflict();Db.Add(new Wusool.Domain.Communication.AuditEvent{Id=Guid.NewGuid(),ActorId=User.FindFirstValue(ClaimTypes.NameIdentifier)!,Action="revoke-identity-sessions",ResourceType="identity-account",ResourceId=id,Reason=input.Reason,OccurredAt=DateTimeOffset.UtcNow});await Db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(new{version=user.ConcurrencyStamp});});

 // Admin edit of a visitor's contact details (name, phone, city). Identity, email and roles are not changed here.
 [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
 public sealed record ProfileRequest([Required]string Version,[Required,MaxLength(80)]string Name,[MaxLength(24)]string? Phone,[MaxLength(80)]string? City,[Required,MaxLength(2000)]string Reason);
 [HttpPut("/api/admin/accounts/{id}/profile"),RequestSizeLimit(8192)]
 public Task<IActionResult> EditProfile(string id,ProfileRequest input,CancellationToken ct)=>Run(async()=>{
  if(string.IsNullOrWhiteSpace(input.Name)||string.IsNullOrWhiteSpace(input.Reason))return BadRequest();
  await using var tx=await Db.Database.BeginTransactionAsync(ct);var user=await Users.FindByIdAsync(id);if(user is null)return NotFound();
  if(user.Id==User.FindFirstValue(ClaimTypes.NameIdentifier)||await Users.IsInRoleAsync(user,"Admin"))return Forbid();
  if(user.ConcurrencyStamp!=input.Version)return StatusCode(412);
  var profile=await Db.UserProfiles.Include(p=>p.Career).SingleOrDefaultAsync(p=>p.UserId==id,ct);
  var now=DateTimeOffset.UtcNow;
  if(profile is null){profile=new Wusool.Domain.Profiles.UserProfile{UserId=id,Version=Guid.NewGuid()};profile.Career.UserId=id;Db.UserProfiles.Add(profile);}
  profile.Name=input.Name.Trim();profile.ContactPhone=(input.Phone??"").Trim();profile.Career.City=string.IsNullOrWhiteSpace(input.City)?null:input.City.Trim();profile.Version=Guid.NewGuid();
  if(!(await Users.UpdateSecurityStampAsync(user)).Succeeded)return Conflict();
  Db.Add(new Wusool.Domain.Communication.AuditEvent{Id=Guid.NewGuid(),ActorId=User.FindFirstValue(ClaimTypes.NameIdentifier)!,Action="edit-identity-profile",ResourceType="identity-account",ResourceId=id,Reason=input.Reason.Trim(),OccurredAt=now});
  await Db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(new{version=user.ConcurrencyStamp});
 });
 // Permanent delete is only possible for an account with no activity. Personal settings (profile,
 // preferences, access needs) go with it; anything else referencing the account (bookings, reviews,
 // tickets, audit, recruitment, ...) makes the database refuse, and the admin is told to disable instead.
 [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
 public sealed record DeleteRequest([Required]string Version,[Required,MaxLength(2000)]string Reason);
 [HttpPost("/api/admin/accounts/{id}/delete"),RequestSizeLimit(4096)]
 public Task<IActionResult> Delete(string id,DeleteRequest input,CancellationToken ct)=>Run(async()=>{
  if(string.IsNullOrWhiteSpace(input.Reason))return BadRequest();
  var user=await Users.FindByIdAsync(id);if(user is null)return NotFound();
  if(user.Id==User.FindFirstValue(ClaimTypes.NameIdentifier)||await Users.IsInRoleAsync(user,"Admin"))return Forbid();
  if(user.ConcurrencyStamp!=input.Version)return StatusCode(412);
  var email=user.Email;
  await using var tx=await Db.Database.BeginTransactionAsync(ct);
  try{
   Db.Set<Wusool.Domain.Schema.Profiles.UserAccessNeedSelection>().RemoveRange(await Db.Set<Wusool.Domain.Schema.Profiles.UserAccessNeedSelection>().Where(x=>x.UserId==id).ToListAsync(ct));
   Db.UserPreferences.RemoveRange(await Db.UserPreferences.Where(x=>x.UserId==id).ToListAsync(ct));
   Db.UserCareerProfiles.RemoveRange(await Db.UserCareerProfiles.Where(x=>x.UserId==id).ToListAsync(ct));
   Db.UserProfiles.RemoveRange(await Db.UserProfiles.Where(x=>x.UserId==id).ToListAsync(ct));
   await Db.SaveChangesAsync(ct);
   var result=await Users.DeleteAsync(user);
   if(!result.Succeeded){await tx.RollbackAsync(CancellationToken.None);return Conflict(new{code="ACCOUNT_DELETE_FAILED",message="The account could not be deleted. Disable it instead."});}
   Db.Add(new Wusool.Domain.Communication.AuditEvent{Id=Guid.NewGuid(),ActorId=User.FindFirstValue(ClaimTypes.NameIdentifier)!,Action="delete-identity-account",ResourceType="identity-account",ResourceId=id,Reason=input.Reason.Trim()+(email is null?"":" ("+email+")"),OccurredAt=DateTimeOffset.UtcNow});
   await Db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(new{deleted=true});
  }
  catch(DbUpdateException){
   await tx.RollbackAsync(CancellationToken.None);
   return Conflict(new{code="ACCOUNT_HAS_ACTIVITY",message="This account has bookings, reviews, tickets or other history, so it cannot be deleted. Disable (lock) it instead."});
  }
 });
}
