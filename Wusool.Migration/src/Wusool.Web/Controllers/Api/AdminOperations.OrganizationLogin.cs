using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Infrastructure.Profiles;
using Wusool.Domain.Catalog;
namespace Wusool.Web.Controllers.Api;
public sealed partial class AdminOperationsController
{
 private sealed record LoginProvisionInput(Guid Version,string Reason,string CurrentPassword);
 [HttpGet("/api/admin/organizations/login-access")]
 public Task<IActionResult> OrganizationLoginStates(CancellationToken ct)=>Run(async()=>{
  var organizations=await db.Set<Organization>().AsNoTracking().Where(o=>!o.IsDeleted).OrderBy(o=>o.Name).Select(o=>new{o.Id,o.ContactEmail,o.RepresentativeUserId}).ToArrayAsync(ct);
  var addresses=organizations.Where(o=>o.ContactEmail!=null).Select(o=>o.ContactEmail!.Trim().ToUpper()).ToArray();
  var primaryIds=organizations.Where(o=>o.RepresentativeUserId!=null).Select(o=>o.RepresentativeUserId).ToArray();
  var accounts=await db.Users.AsNoTracking().Where(u=>(u.NormalizedEmail!=null&&addresses.Contains(u.NormalizedEmail))||primaryIds.Contains(u.Id)).Select(u=>new{u.Id,u.Email,u.NormalizedEmail,u.EmailConfirmed,hasPassword=u.PasswordHash!=null,admin=db.UserRoles.Any(ur=>ur.UserId==u.Id&&db.Roles.Any(r=>r.Id==ur.RoleId&&r.Name=="Admin"))}).ToArrayAsync(ct);
  var invitations=await db.DeliveryOutbox.AsNoTracking().Where(x=>x.Channel==OrganizationLoginProvisioning.Channel).Select(x=>new{x.RecipientUserId,x.Destination,x.State}).ToArrayAsync(ct);
  return new{items=organizations.Select(o=>{var account=accounts.SingleOrDefault(u=>u.Id==o.RepresentativeUserId)??accounts.SingleOrDefault(u=>u.NormalizedEmail==o.ContactEmail?.Trim().ToUpperInvariant());var invite=invitations.SingleOrDefault(i=>i.RecipientUserId==account?.Id&&i.Destination==o.ContactEmail?.Trim());return new{o.Id,loginEmail=account?.Email,registered=account!=null&&!account.admin,canSignIn=account!=null&&!account.admin&&account.EmailConfirmed&&account.hasPassword&&o.RepresentativeUserId==account.Id,state=account?.admin==true?"admin-email-conflict":invite?.State??(account==null?"not-registered":"registered")};})};
 });
 [HttpPost("/api/admin/organizations/{id:guid}/login-access"),RequestSizeLimit(8192)]
 public Task<IActionResult> ProvisionOrganizationLogin(Guid id,JsonElement body,CancellationToken ct)=>Run(async()=>{
  var input=ManagementController.Input<LoginProvisionInput>(body);if(input.Version==Guid.Empty||string.IsNullOrWhiteSpace(input.CurrentPassword)||input.CurrentPassword.Length>1024)throw new ResourceFailure(400,"VALIDATION_ERROR","Current organization version and Admin password are required.");
  var users=HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();var admin=await users.GetUserAsync(User)??throw Missing();
  if(!(await HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>().CheckPasswordSignInAsync(admin,input.CurrentPassword,true)).Succeeded)throw new ResourceFailure(403,"ADMIN_PASSWORD_INCORRECT","Admin password could not be verified.");
  var service=HttpContext.RequestServices.GetRequiredService<OrganizationLoginProvisioning>();var result=await service.Provision(id,input.Version,Actor,input.Reason,ct);
  if(result.State=="confirmation-queued")await service.Dispatch(id,ct);return result;
 });
}
