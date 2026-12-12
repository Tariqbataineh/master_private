using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Infrastructure.Payments;

namespace Wusool.Web.Controllers.Billing;

// CliQ (JoPACC PIS) sandbox billing for organizations. Identity, price, authority and payment
// status are server-controlled; the browser only selects a configured price and branch count.
[Authorize(Roles = "Organization")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrganizationCliqController(CliqSandboxBilling billing) : Controller
{
    string Owner => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new ResourceFailure(401, "UNAUTHENTICATED", "Server identity missing.");

    async Task<IActionResult> Run(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (ResourceFailure e) { return StatusCode(e.Status, new { code = e.Code, message = e.Message }); }
        catch (DbUpdateConcurrencyException) { return StatusCode(409, new { code = "PAYMENT_CHANGED", message = "Reconcile payment before retrying." }); }
        catch (Exception e) when (e is DbException or DbUpdateException) { return StatusCode(503, new { code = "PAYMENT_STORAGE_UNAVAILABLE", message = "Payment storage unavailable; no success confirmed." }); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException or JsonException or KeyNotFoundException)
        { return StatusCode(503, new { code = "CLIQ_UNAVAILABLE", message = "JoPACC did not confirm the operation. Reconcile the same payment; do not create a duplicate." }); }
    }

    public sealed record CheckoutInput(Guid PriceId, Guid CommandId, int BranchCount);

    [HttpGet("/org/actions/billing/cliq/options")]
    public IActionResult Options() => Ok(new { enabled = billing.Ready, mode = "Sandbox", provider = "JoPACC CliQ" });

    [HttpPost("/org/actions/billing/cliq/checkout"), ValidateAntiForgeryToken, RequestSizeLimit(4096)]
    public Task<IActionResult> Checkout([FromBody] JsonElement body, CancellationToken ct) => Run(async () =>
    {
        var v = Wusool.Web.Controllers.Api.ManagementController.Input<CheckoutInput>(body);
        return Ok(await billing.CheckoutAsync(Owner, v.PriceId, v.CommandId, v.BranchCount, ct));
    });

    public sealed record AddOnInput(Guid CommandId, int AddBranches);

    [HttpPost("/org/actions/billing/cliq/addon"), ValidateAntiForgeryToken, RequestSizeLimit(4096)]
    public Task<IActionResult> AddOn([FromBody] JsonElement body, CancellationToken ct) => Run(async () =>
    {
        var v = Wusool.Web.Controllers.Api.ManagementController.Input<AddOnInput>(body);
        return Ok(await billing.AddOnCheckoutAsync(Owner, v.CommandId, v.AddBranches, ct));
    });

    [HttpGet("/org/actions/billing/cliq/payments/{id:guid}")]
    public Task<IActionResult> Status(Guid id, CancellationToken ct) => Run(async () => Ok(await billing.StatusAsync(Owner, id, false, ct)));

    [HttpPost("/org/actions/billing/cliq/payments/{id:guid}/verify"), ValidateAntiForgeryToken]
    public Task<IActionResult> Verify(Guid id, CancellationToken ct) => Run(async () => Ok(await billing.StatusAsync(Owner, id, true, ct)));

    [HttpPost("/org/actions/billing/cliq/payments/{id:guid}/cancel-addon"), ValidateAntiForgeryToken]
    public Task<IActionResult> CancelAddOn(Guid id, CancellationToken ct) => Run(async () =>
    {
        await billing.CancelUnconfirmedAddOnAsync(Owner, id, ct);
        return Ok(new { state = "cancelled" });
    });
}
