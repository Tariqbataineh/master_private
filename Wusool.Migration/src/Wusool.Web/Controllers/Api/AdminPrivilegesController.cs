using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Security;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.Authentication;

namespace Wusool.Web.Controllers.Api;

[Authorize(Roles="Admin"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AdminPrivilegesController(WusoolDbContext db,UserManager<IdentityUser> users,AdminSecurity security):ApiControllerBase
{
 string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)!;
 async Task<IActionResult> Run(Func<Task<IActionResult>> action)
 {try{return await action();}catch(ResourceFailure e){return StatusCode(e.Status,new ProblemDetails{Status=e.Status,Title=e.Message,Extensions={ ["code"]=e.Code }});}catch(DbUpdateConcurrencyException){return Problem(statusCode:412,title:"Security state changed; reload.");}catch(Exception e)when(e is System.Data.Common.DbException or DbUpdateException){return Problem(statusCode:503,title:"Security change was not confirmed.");}}
 void Audit(string action,string type,string id,string reason)=>db.Add(new AuditEvent{Id=Guid.NewGuid(),ActorId=Actor,Action=action,ResourceType=type,ResourceId=id,Reason=reason,OccurredAt=DateTimeOffset.UtcNow});
 [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
 public sealed record GrantInput([Required,MaxLength(450)]string RoleId,[Required,MaxLength(100)]string Code,bool Granted,Guid? Version,[Required,MinLength(3),MaxLength(2000)]string Reason);
 [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
 public sealed record RequestInput(Guid CommandId,[Required,MaxLength(450)]string TargetUserId,[Required,RegularExpression("^(grant-admin|revoke-admin)$")]string Operation,[Required,MinLength(3),MaxLength(2000)]string Reason);
 [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
 public sealed record ReviewInput(Guid Version,bool Approve,[Required,MinLength(3),MaxLength(2000)]string Reason);
 [HttpGet("/api/admin/security/permissions")]
 public Task<IActionResult> Permissions(CancellationToken ct)=>Run(async()=>Ok(new{catalog=AdminPermissions.Codes,roles=await db.Roles.AsNoTracking().Where(r=>r.Name=="Admin").Select(r=>new{r.Id,r.Name}).ToArrayAsync(ct),grants=await(from rp in db.RolePermissions.AsNoTracking() join p in db.PermissionDefinitions on rp.PermissionId equals p.Id join r in db.Roles on rp.RoleId equals r.Id where r.Name=="Admin" select new{rp.RoleId,p.Code,rp.Version}).ToArrayAsync(ct)}));
 [HttpPost("/api/admin/security/permissions"),RequestSizeLimit(8192)]
 public Task<IActionResult> Permission(GrantInput input,CancellationToken ct)=>Run(async()=>{
  if(!AdminPermissions.Codes.Contains(input.Code)||string.IsNullOrWhiteSpace(input.Reason))throw new ResourceFailure(400,"INVALID_PERMISSION","Select a supported permission and a reason.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  if(!await db.Roles.AnyAsync(r=>r.Id==input.RoleId&&r.Name=="Admin",ct))throw new ResourceFailure(403,"FORBIDDEN","Admin permissions cannot grant access to another portal role.");
  var p=await db.PermissionDefinitions.SingleOrDefaultAsync(p=>p.Code==input.Code,ct);
  var grant=p==null?null:await db.RolePermissions.SingleOrDefaultAsync(r=>r.RoleId==input.RoleId&&r.PermissionId==p.Id,ct);
  if(grant?.Version!=input.Version)throw new ResourceFailure(412,"CONFLICT","Permission assignment changed.");
  // No bootstrap bypass and no way to strand the policy editor by removing its only control-plane grant.
  if(!input.Granted&&input.Code=="security.permissions.manage")throw new ResourceFailure(409,"CONTROL_PLANE_GRANT_PROTECTED","This control-plane grant requires an independently reviewed operator recovery procedure.");
  if(input.Granted&&grant==null){if(p==null){p=new(){Code=input.Code,Description="Enforced WUSOOL Admin permission"};db.Add(p);}grant=new(){RoleId=input.RoleId,PermissionId=p.Id};db.Add(grant);}
  else if(!input.Granted&&grant!=null)db.Remove(grant);
  Audit(input.Granted?"grant-role-permission":"revoke-role-permission","identity-role",input.RoleId,input.Code+": "+input.Reason.Trim());await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(new{input.RoleId,input.Code,input.Granted,version=input.Granted?grant?.Version:null});
 });
 [HttpGet("/api/admin/security/privileged-requests")]
 public Task<IActionResult> Requests(CancellationToken ct)=>Run(async()=>Ok(new{items=await db.PrivilegedAccessRequests.AsNoTracking().Where(r=>r.State.StartsWith("grant-admin-")||r.State.StartsWith("revoke-admin-")).OrderByDescending(r=>r.CreatedAt).Take(100).Select(r=>new{r.Id,r.RequestedById,r.TargetUserId,r.Reason,r.State,r.ExpiresAt,r.Version,r.ReviewedById}).ToArrayAsync(ct)}));
 [HttpPost("/api/admin/security/privileged-requests"),RequestSizeLimit(8192)]
 public Task<IActionResult> CreateRequest(RequestInput input,CancellationToken ct)=>Run(async()=>{
  if(input.CommandId==Guid.Empty||input.TargetUserId==Actor||string.IsNullOrWhiteSpace(input.Reason))throw new ResourceFailure(400,"INVALID_REQUEST","Explicit retry ID, another target and a reason are required.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  await EligibleTarget(input.TargetUserId,input.Operation,ct);
  var row=await db.PrivilegedAccessRequests.SingleOrDefaultAsync(r=>r.Id==input.CommandId,ct);
  if(row!=null){if(row.RequestedById!=Actor||row.TargetUserId!=input.TargetUserId||row.Reason!=input.Reason.Trim()||row.State!=input.Operation+"-pending")throw new ResourceFailure(409,"IDEMPOTENCY_CONFLICT","Retry contents differ.");}
  else{row=new(){Id=input.CommandId,RequestedById=Actor,TargetUserId=input.TargetUserId,Reason=input.Reason.Trim(),State=input.Operation+"-pending",ExpiresAt=DateTimeOffset.UtcNow.AddMinutes(15)};db.Add(row);Audit("request-"+input.Operation,"privileged-access-request",row.Id.ToString(),row.Reason);await db.SaveChangesAsync(ct);}
  await tx.CommitAsync(ct);return Ok(new{row.Id,row.State,row.Version,row.ExpiresAt});
 });
 async Task<IdentityUser> EligibleTarget(string id,string operation,CancellationToken ct)
 {
  var target=await users.FindByIdAsync(id)??throw new ResourceFailure(404,"NOT_FOUND","Target account not found.");var roles=await users.GetRolesAsync(target);
  if(roles.Count!=1||roles[0]!=(operation=="grant-admin"?"User":"Admin")||!target.EmailConfirmed||!await users.HasPasswordAsync(target)||(!EmailOtpPolicy.Enabled(HttpContext.RequestServices.GetRequiredService<IConfiguration>())&&!await users.GetTwoFactorEnabledAsync(target))||await users.IsLockedOutAsync(target)||await db.AccountSecurityStates.AnyAsync(s=>s.UserId==id&&s.DisabledAt!=null,ct))throw new ResourceFailure(409,"TARGET_NOT_ELIGIBLE","Target must have one eligible existing role, confirmed email, password and the active second-factor policy. Organization ownership is never reassigned.");
  return target;
 }
 [HttpPost("/api/admin/security/privileged-requests/{id:guid}/review"),RequestSizeLimit(8192)]
 public Task<IActionResult> Review(Guid id,ReviewInput input,CancellationToken ct)=>Run(async()=>{
  if(string.IsNullOrWhiteSpace(input.Reason))throw new ResourceFailure(400,"INVALID_REASON","An explicit review reason is required.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var row=await db.PrivilegedAccessRequests.SingleOrDefaultAsync(r=>r.Id==id,ct)??throw new ResourceFailure(404,"NOT_FOUND","Request not found.");
  if(row.Version!=input.Version)throw new ResourceFailure(412,"CONFLICT","Request changed.");
  if(row.RequestedById==Actor||row.TargetUserId==Actor)throw new ResourceFailure(403,"INDEPENDENT_REVIEW_REQUIRED","Requester, reviewer and target must be different people.");
  if(row.State is not("grant-admin-pending" or "revoke-admin-pending")||row.ExpiresAt==null||row.ExpiresAt<=DateTimeOffset.UtcNow)throw new ResourceFailure(409,"REQUEST_UNAVAILABLE","Request expired or already processed.");
  var requester=await security.ActiveAdmin(row.RequestedById,ct);if(!requester.EmailConfirmed||(!EmailOtpPolicy.Enabled(HttpContext.RequestServices.GetRequiredService<IConfiguration>())&&!await users.GetTwoFactorEnabledAsync(requester))||!await security.Granted(row.RequestedById,"security.admins.manage",ct))throw new ResourceFailure(403,"REQUESTER_PERMISSION_REVOKED","Requester no longer has approval authority.");
  var operation=row.State[..^8];
  if(input.Approve)
  {
   var target=await EligibleTarget(row.TargetUserId,operation,ct);var oldRole=operation=="grant-admin"?"User":"Admin";var newRole=operation=="grant-admin"?"Admin":"User";
   if(!await db.Roles.AnyAsync(r=>r.Name==newRole,ct))throw new ResourceFailure(409,"ROLE_UNAVAILABLE","The destination role must already exist.");
   if(operation=="revoke-admin"&&await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id join u in db.Users on ur.UserId equals u.Id where r.Name=="Admin"&&u.EmailConfirmed&&u.TwoFactorEnabled&&(!u.LockoutEnabled||u.LockoutEnd==null||u.LockoutEnd<=DateTimeOffset.UtcNow)&&!db.AccountSecurityStates.Any(s=>s.UserId==u.Id&&s.DisabledAt!=null) select u.Id).Distinct().CountAsync(ct)<=1)throw new ResourceFailure(409,"LAST_ADMIN_PROTECTED","The last active Admin cannot be removed.");
   if(!(await users.RemoveFromRoleAsync(target,oldRole)).Succeeded||!(await users.AddToRoleAsync(target,newRole)).Succeeded||!(await users.UpdateSecurityStampAsync(target)).Succeeded)throw new ResourceFailure(409,"ROLE_CHANGE_FAILED","Privileged transition was not committed.");
  }
  row.State=operation+(input.Approve?"-approved":"-rejected");row.ReviewedById=Actor;row.ReviewedAt=DateTimeOffset.UtcNow;
  Audit(row.State,"privileged-access-request",row.Id.ToString(),input.Reason.Trim());await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(new{row.Id,row.State,row.Version});
 });
}
