using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Communication;
using Wusool.Domain.Schema.Communication;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 // Only unlocked, non-disabled verified Admin identities can handle platform-wide support.
 private IQueryable<Microsoft.AspNetCore.Identity.IdentityUser> SupportAgents(){var now=DateTimeOffset.UtcNow;return db.Users.Where(u=>u.EmailConfirmed&&(Wusool.Web.Authentication.EmailOtpPolicy.Enabled(HttpContext.RequestServices.GetRequiredService<IConfiguration>())||u.TwoFactorEnabled)&&(!u.LockoutEnabled||u.LockoutEnd==null||u.LockoutEnd<=now)&&!db.Set<Wusool.Domain.Schema.Security.AccountSecurityState>().Any(s=>s.UserId==u.Id&&s.DisabledAt!=null)&&db.UserRoles.Any(ur=>ur.UserId==u.Id&&db.Roles.Any(r=>r.Id==ur.RoleId&&r.Name=="Admin")));}
 [HttpGet("/api/admin/support-agents")]
 public Task<IActionResult> SupportAgentsList([FromQuery]int page=1,CancellationToken ct=default)=>Run(async()=>{Page(page);var q=SupportAgents().AsNoTracking();return new{page,total=await q.CountAsync(ct),items=await q.OrderBy(u=>u.Id).Skip((page-1)*100).Take(100).Select(u=>new{u.Id,u.Email}).ToListAsync(ct)};},"page");
 private sealed record SupportRoutingInput(string? Priority,string? AssignedToUserId,string Reason);
 [HttpPatch("/api/admin/support-requests/{id:guid}/routing"),RequestSizeLimit(8192)]
 public Task<IActionResult> RouteSupport(Guid id,JsonElement body,CancellationToken ct)=>Run(async()=>{
  var input=ManagementController.Input<SupportRoutingInput>(body);var expected=Expected();
  if(input.Priority is not(null or "Low" or "Medium" or "High" or "Urgent")||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000||input.AssignedToUserId?.Length>450)throw Invalid("Supported priority, eligible Admin assignee and reason required.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var row=await db.Set<SupportRequest>().SingleOrDefaultAsync(s=>s.Id==id,ct)??throw Missing();
  if(row.Version!=expected)throw new ResourceFailure(412,"CONFLICT","Case changed; reload before routing.");
  if(input.AssignedToUserId!=null&&!await SupportAgents().AnyAsync(u=>u.Id==input.AssignedToUserId,ct))throw Invalid("Assignee is not an eligible active Admin.");
  var before=JsonSerializer.Serialize(new{row.Priority,row.AssignedToUserId});row.Priority=input.Priority;row.AssignedToUserId=input.AssignedToUserId;row.Version=Guid.NewGuid();
  var detail=before+" -> "+JsonSerializer.Serialize(new{row.Priority,row.AssignedToUserId})+"; "+input.Reason.Trim();
  db.Add(new SupportCaseEvent{RequestId=id,ActorId=Actor,FromState=row.Status,ToState=row.Status,Reason=detail});Audit("support-routing","support-request",id.ToString(),detail);
  await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{row.Id,row.Priority,row.AssignedToUserId,row.Version};
 });
}
