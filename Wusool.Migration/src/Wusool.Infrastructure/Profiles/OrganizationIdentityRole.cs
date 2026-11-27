using Microsoft.AspNetCore.Identity;
using Wusool.Application.Catalog;
namespace Wusool.Infrastructure.Profiles;

public static class OrganizationIdentityRole
{
 // Caller must own the approval/activation transaction; never retain the User role.
 public static async Task AssignAsync(UserManager<IdentityUser> users, IdentityUser user)
 {
  var assigned=await users.GetRolesAsync(user);
  if(assigned.Count>1||assigned.Any(r=>r is not("User" or "Organization")))
   throw new ResourceFailure(409,"ROLE_CONFLICT","Admin and ambiguous identities cannot become organization accounts.");
  if(assigned.Count==1&&assigned[0]=="Organization")return;
  if(assigned.Contains("User")&&!(await users.RemoveFromRoleAsync(user,"User")).Succeeded)
   throw new ResourceFailure(409,"ROLE_CHANGE_FAILED","User role removal failed.");
  IdentityResult added;
  // Roles are operator-provisioned (InitialAdmin provision-organization-role). A missing
  // role is a deployment step, reported clearly instead of an unhandled 500.
  try{added=await users.AddToRoleAsync(user,"Organization");}
  catch(InvalidOperationException e)when(e.Message.Contains("does not exist",StringComparison.OrdinalIgnoreCase))
  {throw new ResourceFailure(503,"ORGANIZATION_ROLE_NOT_PROVISIONED","The Organization role is not provisioned. Run the operator role provisioning step first.");}
  if(!added.Succeeded||!(await users.UpdateSecurityStampAsync(user)).Succeeded)
   throw new ResourceFailure(409,"ROLE_CHANGE_FAILED","Organization role transition failed.");
 }
}
