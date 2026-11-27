using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Security;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 [HttpGet("/api/admin/security/overview")]public Task<IActionResult> SecurityOverview(CancellationToken ct)=>Run(async()=>{var now=DateTimeOffset.UtcNow;return new{roles=User.FindAll(ClaimTypes.Role).Select(c=>c.Value).Distinct().ToArray(),lockedAccounts=await db.Users.AsNoTracking().CountAsync(u=>u.LockoutEnabled&&u.LockoutEnd!=null&&u.LockoutEnd>now,ct),currentFailedAttemptCounters=await db.Users.AsNoTracking().SumAsync(u=>u.AccessFailedCount,ct),auditEntries=await db.Set<AuditEvent>().AsNoTracking().CountAsync(ct),failedCounterAccounts=await db.Users.AsNoTracking().Where(u=>u.AccessFailedCount>0).OrderByDescending(u=>u.AccessFailedCount).ThenBy(u=>u.Id).Take(100).Select(u=>new{u.Id,u.Email,u.AccessFailedCount,locked=u.LockoutEnabled&&u.LockoutEnd!=null&&u.LockoutEnd>now}).ToListAsync(ct),historicalLoginIngestion="from-current-deployment-forward",impersonation="unavailable"};});
 [HttpGet("/api/admin/security/roles")]public Task<IActionResult> SecurityRoles([FromQuery]int page=1,CancellationToken ct=default)=>Run(async()=>{Page(page);var q=db.Roles.AsNoTracking();var rows=await q.OrderBy(r=>r.Name).ThenBy(r=>r.Id).Skip((page-1)*100).Take(100).Select(r=>new{r.Id,r.Name,assignedUsers=db.UserRoles.Count(ur=>ur.RoleId==r.Id)}).ToListAsync(ct);var ids=rows.Select(r=>r.Id).ToArray();var codes=await(from rp in db.Set<RolePermission>().AsNoTracking() join p in db.Set<PermissionDefinition>() on rp.PermissionId equals p.Id where ids.Contains(rp.RoleId) select new{rp.RoleId,p.Code}).ToListAsync(ct);var byRole=codes.ToLookup(p=>p.RoleId);return new{total=await q.CountAsync(ct),page,items=rows.Select(r=>new{r.Id,r.Name,r.assignedUsers,storedPermissionCodes=byRole[r.Id].Select(p=>p.Code).ToArray()}).ToArray(),enforcement="live-sql-role-permissions-and-resource-policies",fineGrainedEditor="/api/admin/security/permissions"};},"page");
 [HttpGet("/api/admin/security/session-records")]public Task<IActionResult> SessionRecords([FromQuery]int page=1,CancellationToken ct=default)=>Run(async()=>{Page(page);var q=db.Set<AccountSession>().AsNoTracking();return new{total=await q.CountAsync(ct),page,cookieBinding="enforced-new-login-legacy-rejected",items=await q.OrderByDescending(s=>s.IssuedAt).ThenBy(s=>s.Id).Skip((page-1)*100).Take(100).Select(s=>new{s.Id,s.UserId,s.DeviceLabel,s.IssuedAt,s.ExpiresAt,s.LastSeenAt,s.RevokedAt,s.Version}).ToListAsync(ct)};},"page");
 private sealed record RevokeDeviceInput(string Reason);
 [HttpPost("/api/admin/security/session-records/{id:guid}/revoke"),RequestSizeLimit(4096)]
 public Task<IActionResult> RevokeDevice(Guid id,System.Text.Json.JsonElement body,CancellationToken ct)=>Run(async()=>{
  var input=ManagementController.Input<RevokeDeviceInput>(body);var expected=Expected();if(string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)throw Invalid("Revocation reason required.");
  await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);var session=await db.Set<AccountSession>().SingleOrDefaultAsync(s=>s.Id==id,ct)??throw Missing();if(session.Version!=expected)throw new Wusool.Application.Catalog.ResourceFailure(412,"CONFLICT","Session changed.");
  session.RevokedAt??=DateTimeOffset.UtcNow;Audit("revoke-device-session","account-session",id.ToString(),input.Reason.Trim());await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{session.Id,session.RevokedAt,session.Version};
 });
}
