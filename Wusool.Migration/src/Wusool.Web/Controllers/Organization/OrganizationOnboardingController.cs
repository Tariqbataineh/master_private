using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Application.Catalog;
using Wusool.Web.Configuration;
namespace Wusool.Web.Controllers.OrganizationPortal;

// Pending applicants have no Organization privileges. This exposes only their own request status.
[Authorize(Roles="User,Organization"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OrganizationOnboardingController:Controller
{
 private IOrganizationOnboarding Service=>HttpContext.RequestServices.GetRequiredService<IOrganizationOnboarding>();
 [HttpGet("/org/html/registration-pending.html")]
 public async Task<IActionResult> Pending(CancellationToken ct)
 {
  try{var owner=User.FindFirstValue(ClaimTypes.NameIdentifier);if(owner is null)return Forbid();if(!User.IsInRole("Organization")&&await Service.StatusAsync(owner,ct) is null)return Forbid();return OrganizationRazorPages.Render(this,"/org/html/registration-pending.html",verifiedOnboarding:true);}
  catch(DbException){return StatusCode(503);}
 }
 [HttpGet("/org/onboarding/status")]
 public async Task<IActionResult> Status(CancellationToken ct)
 {
  try{if(Request.Query.Count!=0)return BadRequest();var owner=User.FindFirstValue(ClaimTypes.NameIdentifier);if(owner is null)return Forbid();var value=await Service.StatusAsync(owner,ct);return value is null?NotFound():Ok(value);}
  catch(DbException){return Problem(statusCode:503,title:"Registration status unavailable; no approval is implied.");}
 }
}

