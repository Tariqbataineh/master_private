using System.Data.Common;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Billing;
using Wusool.Application.Catalog;
namespace Wusool.Web.Controllers.Billing;
[Authorize(Roles="Organization")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OrganizationStripeController(IStripeBilling billing):Controller
{
 string Owner=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new ResourceFailure(401,"UNAUTHENTICATED","Server identity missing.");
 async Task<IActionResult> Run(Func<Task<IActionResult>> action){try{return await action();}catch(ResourceFailure e){return StatusCode(e.Status,new{code=e.Code,message=e.Message});}catch(DbUpdateConcurrencyException){return StatusCode(409,new{code="PAYMENT_CHANGED",message="Reconcile payment before retrying."});}catch(Exception e)when(e is DbException or DbUpdateException){return StatusCode(503,new{code="PAYMENT_STORAGE_UNAVAILABLE",message="Payment storage unavailable; no success confirmed."});}catch(Exception e)when(e is Stripe.StripeException or HttpRequestException or TaskCanceledException){return StatusCode(503,new{code="STRIPE_UNAVAILABLE",message="Stripe did not confirm the operation. Retry with the same command or reconcile; do not create a duplicate payment."});}}
 [HttpGet("/org/actions/billing/stripe/options")]
 public Task<IActionResult> Options(CancellationToken ct)=>Run(async()=>Ok(await billing.OptionsAsync(Owner,ct)));
 public sealed record CheckoutInput(Guid PriceId,Guid CommandId,int BranchCount);
 [HttpPost("/org/actions/billing/stripe/checkout"),ValidateAntiForgeryToken,RequestSizeLimit(4096)]
 public Task<IActionResult> Checkout([FromBody]JsonElement body,CancellationToken ct)=>Run(async()=>{var v=Wusool.Web.Controllers.Api.ManagementController.Input<CheckoutInput>(body);if(billing is not Wusool.Infrastructure.Payments.StripeBilling dynamicBilling)return StatusCode(503,new{code="DYNAMIC_BILLING_UNAVAILABLE"});return Ok(await dynamicBilling.CheckoutForBranchesAsync(Owner,v.PriceId,v.CommandId,v.BranchCount,ct));});
 public sealed record AddOnInput(Guid CommandId,int AddBranches);
 // Server-side prorated quote for adding branches to the active paid term (shared by card and CliQ).
 [HttpGet("/org/actions/billing/addon/quote")]
 public Task<IActionResult> AddOnQuote([FromQuery]int branches,CancellationToken ct)=>Run(async()=>{if(billing is not Wusool.Infrastructure.Payments.StripeBilling b)return StatusCode(503,new{code="DYNAMIC_BILLING_UNAVAILABLE"});return Ok(await b.AddOnQuoteAsync(Owner,branches,ct));});
 [HttpPost("/org/actions/billing/stripe/addon"),ValidateAntiForgeryToken,RequestSizeLimit(4096)]
 public Task<IActionResult> AddOn([FromBody]JsonElement body,CancellationToken ct)=>Run(async()=>{var v=Wusool.Web.Controllers.Api.ManagementController.Input<AddOnInput>(body);if(billing is not Wusool.Infrastructure.Payments.StripeBilling b)return StatusCode(503,new{code="DYNAMIC_BILLING_UNAVAILABLE"});return Ok(await b.AddOnCheckoutAsync(Owner,v.CommandId,v.AddBranches,ct));});
 [HttpPost("/org/actions/billing/stripe/payments/{id:guid}/cancel-addon"), ValidateAntiForgeryToken]
 public Task<IActionResult> CancelAddOn(Guid id, CancellationToken ct) => Run(async () =>
 {
  if (billing is not Wusool.Infrastructure.Payments.StripeBilling stripe)
   return StatusCode(503, new { code = "DYNAMIC_BILLING_UNAVAILABLE" });
  await stripe.CancelPendingAddOnAsync(Owner, id, ct);
  return Ok(new { state = "expired" });
 });
 [HttpGet("/org/actions/billing/stripe/payments/{id:guid}")]
 public Task<IActionResult> Status(Guid id,CancellationToken ct)=>Run(async()=>Ok(await billing.StatusAsync(Owner,id,false,ct)));
 [HttpPost("/org/actions/billing/stripe/payments/{id:guid}/verify"),ValidateAntiForgeryToken]
 public Task<IActionResult> Verify(Guid id,CancellationToken ct)=>Run(async()=>Ok(await billing.StatusAsync(Owner,id,true,ct)));
 // Stripe alone authenticates this action using its signature over the unmodified raw body.
 [AllowAnonymous,IgnoreAntiforgeryToken,HttpPost("/payments/stripe/webhook"),RequestSizeLimit(262144)]
 public Task<IActionResult> Webhook(CancellationToken ct)=>Run(async()=>{if(Request.Headers["Stripe-Signature"].Count!=1)return BadRequest(new{code="INVALID_STRIPE_SIGNATURE"});using var reader=new StreamReader(Request.Body,Encoding.UTF8,detectEncodingFromByteOrderMarks:false,leaveOpen:true);var raw=await reader.ReadToEndAsync(ct);if(Encoding.UTF8.GetByteCount(raw)>262144)return StatusCode(413);await billing.WebhookAsync(raw,Request.Headers["Stripe-Signature"].ToString(),ct);return Ok(new{received=true});});
}

