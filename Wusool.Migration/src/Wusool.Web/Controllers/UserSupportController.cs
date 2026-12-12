using System.Security.Claims;
using System.Data.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Application.Communication;
using Wusool.Web.Configuration;
using Wusool.Web.Models.UserPages;
namespace Wusool.Web.Controllers;

[Authorize(Roles="User")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class UserSupportController : Controller
{
    [HttpGet("/user/html/my-tickets")]
    public IActionResult TicketsCanonical()=>Redirect("/user/html/my-tickets.html"+Request.QueryString);
    private ISupportRequests Requests => HttpContext.RequestServices.GetRequiredService<ISupportRequests>();
    [HttpGet("/user/html/help-support.html")]
    public IActionResult Help() => UserRazorPages.Render(this,"/user/html/help-support.html");

    [HttpGet("/user/html/support-request.html")]
    [HttpGet("/user/html/support-request")]
    public async Task<IActionResult> Support([FromQuery] Guid? submitted, [FromQuery] Guid? booking, CancellationToken ct)
    {
        if(!ModelState.IsValid || Request.Query["submitted"].Count>1 || Request.Query["booking"].Count>1) return BadRequest();
        if(submitted is Guid id)
        {
            var owner=User.FindFirstValue(ClaimTypes.NameIdentifier);
            if(owner is null)return Forbid();
            try { if(await Requests.GetAsync(owner,id,ct) is null)return NotFound(); }
            catch(Exception e) when(e is DbException or DbUpdateException) { return StatusCode(503); }
        }
        if(booking is Guid bookingId){try{await HttpContext.RequestServices.GetRequiredService<Wusool.Application.Bookings.IBookings>().GetAsync(new(User.FindFirstValue(ClaimTypes.NameIdentifier)!,"User"),bookingId,ct);}catch(ResourceFailure e){return StatusCode(e.Status);}}
        var result=UserRazorPages.Render(this,"/user/html/support-request.html",submitted);if(result is ViewResult view&&view.Model is UserPageViewModel model)view.ViewData.Model=model with{SupportBookingId=booking};return result;
    }

    [HttpPost("/user/support-request"),RequestSizeLimit(32768)]
    public async Task<IActionResult> Submit([FromForm] SupportRequestViewModel model,CancellationToken ct)
    {
        var owner=User.FindFirstValue(ClaimTypes.NameIdentifier);if(owner is null)return Forbid();
        var allowed=new HashSet<string>(["CommandId","Subject","Description","BookingId","__RequestVerificationToken"],StringComparer.OrdinalIgnoreCase);
        if(!ModelState.IsValid || model.CommandId==Guid.Empty || Request.Query.Count!=0 || Request.Form.Files.Count!=0 || Request.Form.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Request.Form.Count || Request.Form.Keys.Any(k=>!allowed.Contains(k)||Request.Form[k].Count!=1))
            return BadRequest(new{code="VALIDATION_ERROR",message="Provide only a unique command, subject and description."});
        try
        {
            var saved=model.BookingId is Guid bookingId?await Requests.CreateForBookingAsync(owner,model.CommandId,bookingId,model.Subject,model.Description,ct):await Requests.CreateAsync(owner,model.CommandId,model.Subject,model.Description,ct);
            // PRG always targets this fixed, self-owned MVC page, never a submitted URL.
            Response.Headers.Location="/user/html/support-request.html?submitted="+saved.Id.ToString("D")+(model.BookingId is Guid b?"&booking="+b.ToString("D"):"");
            return StatusCode(StatusCodes.Status303SeeOther);
        }
        catch(ResourceFailure e){return StatusCode(e.Status,new{code=e.Code,message=e.Message});}
        catch(Exception e) when(e is DbException or DbUpdateException){return StatusCode(503,new{code="STORAGE_UNAVAILABLE",message="Persistence is unconfirmed; retry the same command."});}
    }
}
