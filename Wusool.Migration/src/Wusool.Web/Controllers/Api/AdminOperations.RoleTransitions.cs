using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 private sealed record TransitionInput(string Role,string Version,string Reason);
 [HttpPost("/api/admin/accounts/{id}/portal-role"),Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("authentication"),RequestSizeLimit(4096)]
 public Task<IActionResult> TransitionRole(string id,JsonElement body,CancellationToken ct)=>Run(async()=>{
  var input=ManagementController.Input<TransitionInput>(body);if(input.Role is not("User" or "Organization")||string.IsNullOrWhiteSpace(input.Version)||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)throw Invalid("Existing User/Organization role, current version and explicit reason required. Admin transitions require a separate privileged workflow.");
  if(id==Actor)throw new ResourceFailure(403,"FORBIDDEN","Self role changes are not permitted.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var users=HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();var roles=HttpContext.RequestServices.GetRequiredService<RoleManager<IdentityRole>>();var target=await users.FindByIdAsync(id)??throw Missing();if(target.ConcurrencyStamp!=input.Version)throw new ResourceFailure(412,"CONFLICT","Account changed.");var current=await users.GetRolesAsync(target);if(current.Count!=1||current[0] is not("User" or "Organization"))throw new ResourceFailure(403,"FORBIDDEN","Admin, ambiguous and unsupported role transitions are prohibited. No last Admin can be removed here.");if(!await roles.RoleExistsAsync(input.Role))throw new ResourceFailure(409,"ROLE_UNAVAILABLE","Target role must already exist.");
  var context=await HttpContext.RequestServices.GetRequiredService<IOrganizationAccess>().ContextAsync(id,ct);
  if(input.Role=="Organization"&&(context==null||context.OrganizationStatus!="active"||context.ApprovalStatus!="approved"))throw new ResourceFailure(409,"MEMBERSHIP_REQUIRED","One verified active membership in an approved organization is required.");
  if(input.Role=="User"&&context is not null)throw new ResourceFailure(409,"ORGANIZATION_ACCOUNT","An active organization member cannot be assigned the User role.");
  if(current[0]!=input.Role){if(!(await users.RemoveFromRoleAsync(target,current[0])).Succeeded||!(await users.AddToRoleAsync(target,input.Role)).Succeeded||!(await users.UpdateSecurityStampAsync(target)).Succeeded)throw new ResourceFailure(409,"ROLE_CHANGE_FAILED","Role transition not committed.");Audit("change-portal-role","identity-account",id,current[0]+" -> "+input.Role+"; "+input.Reason.Trim());await db.SaveChangesAsync(ct);}
  await tx.CommitAsync(ct);return new{target.Id,role=input.Role,version=target.ConcurrencyStamp};
 });
}
