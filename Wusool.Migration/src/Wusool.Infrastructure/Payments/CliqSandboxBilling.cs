using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Wusool.Application.Catalog;
using Wusool.Domain.Billing;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Billing;
using Wusool.Infrastructure.Persistence;
using Subscription = Wusool.Domain.Billing.Subscription;
using Invoice = Wusool.Domain.Schema.Billing.Invoice;

namespace Wusool.Infrastructure.Payments;

/// <summary>
/// JoPACC developer sandbox (Jordan Open Finance PIS v0.4.3). Sandbox hosting only (Development or Payments:AllowSandboxInProduction).
/// The public sandbox gateway does not verify Authorization/JWS, so this adapter sends explicit
/// sandbox placeholders. It refuses to run without sandbox hosting or against any other host,
/// so production stays fail-closed until JoPACC issues real credentials and a JWS profile.
/// </summary>
public sealed class JoPaccSandboxRequestSecurity(IConfiguration config, IHostEnvironment env) : IPisRequestSecurity
{
    public const string SandboxHost = "jpcjofsdev.apigw-az-eu.webmethods.io";

    // Development, or a host that opted in to sandbox payments; always pinned to the JoPACC developer sandbox host.
    public static bool Applies(IConfiguration config, IHostEnvironment env) =>
        StripeSandboxSettings.SandboxHostingAllowed(config, env)
        && config.GetValue<bool>("PisPaymentGateway:Sandbox")
        && Uri.TryCreate(config["PisPaymentGateway:BaseUrl"], UriKind.Absolute, out var u)
        && u.Scheme == Uri.UriSchemeHttps && u.Host == SandboxHost;

    internal bool Allows(Uri uri) => Applies(config, env) && uri.Scheme == Uri.UriSchemeHttps && uri.Host == SandboxHost && uri.IsDefaultPort;

    public Task<PisSecurityHeaders> AuthorizeAsync(HttpMethod method, Uri uri, ReadOnlyMemory<byte> exactBody, string idempotencyKey, string interactionId, CancellationToken ct)
        => throw new InvalidOperationException("PIS_SANDBOX_ONLY: unsigned requests are restricted to the JoPACC developer sandbox.");
}

public sealed record CliqPaymentStatus(Guid PaymentId, string State, string? ProviderResult, decimal Amount, string Currency, string? MessageId, string? InstructionId, bool SubscriptionActive);

/// <summary>
/// CliQ (JoPACC PIS) organization billing for the sandbox. Mirrors StripeBilling's invoice,
/// subscription and authority rules. Only ISO 20022 settlement-completed states activate a
/// subscription; "Accepted" counts as settled only when explicitly enabled for the sandbox,
/// because the developer sandbox never progresses beyond acceptance.
/// </summary>
public sealed class CliqSandboxBilling(WusoolDbContext db, IOrganizationAccess access, IServiceProvider services, IConfiguration config, IHostEnvironment env)
{
    // Resolved only after Require(): the typed client cannot be built without a configured BaseUrl.
    PisPaymentGatewayClient Pis => (PisPaymentGatewayClient)(services.GetService(typeof(PisPaymentGatewayClient)) ?? throw new InvalidOperationException("PIS client unavailable."));
    public const string Provider = "JoPaccSandbox";
    internal const int AbandonAfterMinutes = 2;
    const string Origin = "cliq-sandbox";
    static readonly string[] Settled = ["AcceptedSettlementCompleted", "AcceptedCreditSettlementCompleted"];
    static readonly string[] Failed = ["Rejected", "Cancelled", "PaymentCancelled"];

    public bool Ready => config.GetValue<bool>("PisPaymentGateway:Enabled") && JoPaccSandboxRequestSecurity.Applies(config, env);
    bool SettleOnAccepted => config.GetValue<bool>("PisPaymentGateway:SandboxSettleOnAccepted") && JoPaccSandboxRequestSecurity.Applies(config, env);

    static ResourceFailure Invalid(string code, string message, int status = 409) => new(status, code, message);
    void Require() { if (!Ready) throw Invalid("CLIQ_SANDBOX_UNCONFIGURED", "CliQ sandbox is not configured. No payment was created.", 503); }

    async Task<MembershipContext> Owner(string user, CancellationToken ct)
    {
        var c = await access.ContextAsync(user, ct);
        if (c is null || c.MembershipRole != "owner" || !c.AllBranches || c.OrganizationStatus != "active" || c.ApprovalStatus != "approved"
            || !await db.Set<Organization>().AsNoTracking().AnyAsync(o => o.Id == c.OrganizationId && o.RepresentativeUserId == user && !o.IsDeleted, ct))
            throw Invalid("BILLING_AUTHORITY_REQUIRED", "Only the verified primary organization representative may purchase a subscription.", 403);
        return c;
    }

    public async Task<CliqPaymentStatus> CheckoutAsync(string user, Guid priceId, Guid command, int branches, CancellationToken ct)
    {
        Require();
        if (branches < 1 || branches > 100) throw Invalid("INVALID_BRANCH_COUNT", "Choose between 1 and 100 branches.", 400);
        if (command == Guid.Empty) throw Invalid("COMMAND_REQUIRED", "A checkout command identifier is required.", 400);
        var c = await Owner(user, ct);
        // Choosing CliQ ends any unpaid Stripe checkout first (only once Stripe confirms it can no longer be paid).
        if (services.GetService<Wusool.Application.Billing.IStripeBilling>() is StripeBilling stripe
            && !await db.Set<PaymentTransaction>().AsNoTracking().AnyAsync(p => p.Id == command, ct))
            await stripe.ReleaseUnpaidCheckoutsAsync(c.OrganizationId, ct);

        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            var existing = await db.Set<PaymentTransaction>().AsNoTracking().SingleOrDefaultAsync(p => p.Id == command, ct);
            if (existing is not null)
            {
                var old = await db.Set<Invoice>().AsNoTracking().SingleAsync(i => i.Id == existing.InvoiceId, ct);
                if (old.OrganizationId != c.OrganizationId) throw Invalid("FORBIDDEN", "Checkout command is not authorized for this organization.", 403);
                if (existing.Provider != Provider) throw Invalid("COMMAND_CONFLICT", "Checkout command belongs to another request.");
                await tx.CommitAsync(ct);
                // Idempotent replay: never initiate twice for the same command.
                return await StatusAsync(user, command, true, ct);
            }
            else
            {
                var now = DateTimeOffset.UtcNow;
                var price = await db.Set<PlanPrice>().AsNoTracking().SingleOrDefaultAsync(p => p.Id == priceId && (p.ValidFrom == null || p.ValidFrom <= now) && (p.ValidTo == null || p.ValidTo > now), ct)
                    ?? throw Invalid("PRICE_UNAVAILABLE", "The selected price is unavailable.", 404);
                var plan = await db.Set<SubscriptionPlan>().AsNoTracking().SingleOrDefaultAsync(p => p.Id == price.PlanId && p.Enabled, ct)
                    ?? throw Invalid("PLAN_UNAVAILABLE", "Plan unavailable.", 404);
                var months = StripeBilling.Months(price.BillingCycle);
                var expectedCode = branches == 1 ? "wusool-branches-starter" : branches <= 5 ? "wusool-branches-business" : "wusool-branches-enterprise";
                if (plan.Code != expectedCode || price.Currency != "JOD" || (months == 1 && price.Amount != 75m) || (months == 12 && price.Amount != 810m))
                    throw Invalid("DYNAMIC_PLAN_INVALID", "Select the matching branch plan at the configured price.", 400);
                if (await db.Set<Subscription>().AnyAsync(s => s.OrganizationId == c.OrganizationId && (s.Origin == "stripe-sandbox" || s.Origin == Origin)
                        && (s.Status == "awaiting-payment" || s.Status == "active" && s.EndDate > now), ct))
                    throw Invalid("SUBSCRIPTION_IN_PROGRESS", "Reconcile the existing checkout or subscription before purchasing another term.");
                var total = checked(price.Amount * branches);
                var sub = new Subscription { Id = Guid.NewGuid(), OrganizationId = c.OrganizationId, PlanId = plan.Id, Origin = Origin, Status = "awaiting-payment", StartDate = now, EndDate = now.AddMonths(months), NonExpiring = false, UpdatedAt = now, Version = Guid.NewGuid() };
                sub.Entitlements = StripeBilling.Entitlements(await db.Set<PlanEntitlement>().AsNoTracking().Where(e => e.PlanId == plan.Id).ToListAsync(ct), sub.Id);
                sub.Entitlements.Branches = branches;
                var invoice = new Invoice { OrganizationId = c.OrganizationId, SubscriptionId = sub.Id, Number = "CLIQ-SANDBOX-" + command.ToString("N"), Currency = "JOD", Total = total, State = "pending", IssuedAt = now, CreatedAt = now, UpdatedAt = now };
                db.Add(sub); db.Add(invoice);
                db.Add(new InvoiceLine { InvoiceId = invoice.Id, Position = 1, Description = plan.Name + " / " + branches + " branches", Quantity = branches, UnitAmount = price.Amount, Total = total, CreatedAt = now, UpdatedAt = now });
                db.Add(new PaymentTransaction { Id = command, InvoiceId = invoice.Id, Provider = Provider, IdempotencyKey = "wusool-cliq-" + command.ToString("N"), Currency = "JOD", Amount = total, State = "pending", CreatedAt = now, UpdatedAt = now });
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
        }

        return await InitiateAsync(c.OrganizationId, command, ct);
    }

    /// <summary>
    /// CliQ payment for adding branches to the active paid term. Amount is the server quote
    /// (prorated to the remaining days); the new branches end with the current subscription.
    /// </summary>
    public async Task<CliqPaymentStatus> AddOnCheckoutAsync(string user, Guid command, int add, CancellationToken ct)
    {
        Require();
        if (add < 1 || add > BranchAddOns.MaxBranches) throw Invalid("INVALID_BRANCH_COUNT", "Choose between 1 and 100 additional branches.", 400);
        if (command == Guid.Empty) throw Invalid("COMMAND_REQUIRED", "A checkout command identifier is required.", 400);
        var c = await Owner(user, ct);
        if (services.GetService<Wusool.Application.Billing.IStripeBilling>() is StripeBilling stripe
            && !await db.Set<PaymentTransaction>().AsNoTracking().AnyAsync(p => p.Id == command, ct))
            await stripe.ReleaseUnpaidCheckoutsAsync(c.OrganizationId, ct);

        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            var existing = await db.Set<PaymentTransaction>().AsNoTracking().SingleOrDefaultAsync(p => p.Id == command, ct);
            if (existing is not null)
            {
                var old = await db.Set<Invoice>().AsNoTracking().SingleAsync(i => i.Id == existing.InvoiceId, ct);
                if (old.OrganizationId != c.OrganizationId) throw Invalid("FORBIDDEN", "Checkout command is not authorized for this organization.", 403);
                if (existing.Provider != Provider || !old.Number.StartsWith(BranchAddOns.CliqPrefix, StringComparison.Ordinal)) throw Invalid("COMMAND_CONFLICT", "Checkout command belongs to another request.");
                await tx.CommitAsync(ct);
                return await StatusAsync(user, command, true, ct);
            }
            else
            {
                var now = DateTimeOffset.UtcNow;
                await StripeBilling.RequireNoPendingAddOnAsync(db, c.OrganizationId, ct);
                var q = await BranchAddOns.QuoteAsync(db, c.OrganizationId, add, now, ct);
                var invoice = new Invoice { OrganizationId = c.OrganizationId, SubscriptionId = q.SubscriptionId, Number = BranchAddOns.CliqPrefix + command.ToString("N"), Currency = "JOD", Total = q.Total, State = "pending", IssuedAt = now, CreatedAt = now, UpdatedAt = now };
                db.Add(invoice);
                db.Add(new InvoiceLine { InvoiceId = invoice.Id, Position = 1, Description = "Add " + add + " branches until " + q.EndDate.ToString("yyyy-MM-dd"), Quantity = add, UnitAmount = q.UnitAmount, Total = q.Total, CreatedAt = now, UpdatedAt = now });
                db.Add(new PaymentTransaction { Id = command, InvoiceId = invoice.Id, Provider = Provider, IdempotencyKey = "wusool-cliq-" + command.ToString("N"), Currency = "JOD", Amount = q.Total, State = "pending", CreatedAt = now, UpdatedAt = now });
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
        }
        return await InitiateAsync(c.OrganizationId, command, ct);
    }

    public async Task CancelUnconfirmedAddOnAsync(string user, Guid id, CancellationToken ct)
    {
        Require();
        var owner = await Owner(user, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var record = await (
            from payment in db.Set<PaymentTransaction>()
            join invoice in db.Set<Invoice>() on payment.InvoiceId equals invoice.Id
            where payment.Id == id && payment.Provider == Provider && invoice.OrganizationId == owner.OrganizationId
                && invoice.Number.StartsWith(BranchAddOns.CliqPrefix)
            select new { Payment = payment, Invoice = invoice }).SingleOrDefaultAsync(ct)
            ?? throw Invalid("NOT_FOUND", "Sandbox add-branches payment unavailable.", 404);
        if (record.Payment.State == "cancelled" && record.Payment.FailureCode == "CLIQ_SANDBOX_ABANDONED")
        {
            await tx.CommitAsync(ct);
            return;
        }
        var now = DateTimeOffset.UtcNow;
        if (record.Payment.State != "pending" || record.Invoice.State != "pending"
            || record.Payment.ProviderReference != null || record.Payment.CreatedAt > now.AddMinutes(-AbandonAfterMinutes))
            throw Invalid("CLIQ_CANCELLATION_UNAVAILABLE", "Only an inactive sandbox attempt without a JoPACC reference can be closed locally.");
        record.Payment.State = "cancelled";
        record.Payment.FailureCode = "CLIQ_SANDBOX_ABANDONED";
        record.Payment.UpdatedAt = now;
        record.Payment.Version = Guid.NewGuid();
        record.Invoice.State = "expired";
        record.Invoice.UpdatedAt = now;
        record.Invoice.Version = Guid.NewGuid();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    // The JoPACC developer sandbox backend is frequently down: its gateway answers every PIS call with
    // HTTP 500 after a 30 s backend timeout. Remember an outage briefly so later attempts don't wait again.
    static DateTimeOffset sandboxDownUntil = DateTimeOffset.MinValue;
    const string LocalResult = "LocalSandboxSimulated";
    bool LocalFallback => config.GetValue<bool>("PisPaymentGateway:SandboxLocalFallback") && JoPaccSandboxRequestSecurity.Applies(config, env);

    async Task<CliqPaymentStatus> InitiateAsync(Guid org, Guid command, CancellationToken ct)
    {
        var payment = await db.Set<PaymentTransaction>().SingleAsync(p => p.Id == command, ct);
        var inv = await db.Set<Invoice>().AsNoTracking().SingleAsync(i => i.Id == payment.InvoiceId, ct);
        var body = InitiationJson(payment, inv);
        HttpResponseMessage? sent = null;
        if (DateTimeOffset.UtcNow >= sandboxDownUntil)
        {
            try { sent = await Pis.InitiateAsync(body, command.ToString(), Guid.NewGuid().ToString(), ct); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested) { }
        }
        using var response = sent;
        // 5xx and 408 (gateway timeout) both mean the sandbox backend never answered.
        if (response is null || (int)response.StatusCode >= 500 || (int)response.StatusCode == 408)
        {
            // Sandbox only (Ready requires the JoPACC sandbox host): no real money moves, so an unreachable
            // sandbox must never leave the attempt pending and block every later payment.
            sandboxDownUntil = DateTimeOffset.UtcNow.AddMinutes(5);
            return await SandboxUnavailableAsync(org, payment, ct);
        }
        sandboxDownUntil = DateTimeOffset.MinValue;
        var raw = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;
            // Duplicate keys and rate limits do not establish whether the provider accepted the request.
            if (status is not (409 or 425 or 429))
                await Finish(payment.Id, "failed", "PIS_HTTP_" + status, null, ct);
            throw Invalid("CLIQ_INITIATION_FAILED", "JoPACC did not confirm the payment initiation (HTTP " + status + ").", 502);
        }
        using var doc = JsonDocument.Parse(raw);
        var batch = doc.RootElement;
        var messageId = ReadString(batch, "messageId");
        var first = default(JsonElement);
        if (batch.ValueKind == JsonValueKind.Object && batch.TryGetProperty("instructionsInfo", out var instructions)
            && instructions.ValueKind == JsonValueKind.Array && instructions.GetArrayLength() > 0)
        {
            if (instructions.GetArrayLength() != 1)
                throw Invalid("CLIQ_RESPONSE_INVALID", "JoPACC returned unexpected payment instructions.", 502);
            first = instructions[0];
        }
        var instructionId = ReadString(first, "instructionId");
        var result = ReadString(first, "result") ?? ReadString(batch, "totalResult");
        if (string.IsNullOrWhiteSpace(messageId)) throw Invalid("CLIQ_RESPONSE_INVALID", "JoPACC returned no payment reference.", 502);
        payment.ProviderReference = string.IsNullOrWhiteSpace(instructionId) ? messageId : messageId + "/" + instructionId;
        payment.UpdatedAt = DateTimeOffset.UtcNow; payment.Version = Guid.NewGuid();
        await db.SaveChangesAsync(ct);
        await Apply(payment.Id, result, ct);
        return await Read(org, command, result, ct);
    }

    async Task<CliqPaymentStatus> SandboxUnavailableAsync(Guid org, PaymentTransaction payment, CancellationToken ct)
    {
        if (LocalFallback)
        {
            // Development sandbox stand-in: settles locally with a clearly marked reference.
            payment.ProviderReference = "LOCALSIM-" + payment.Id.ToString("N");
            payment.UpdatedAt = DateTimeOffset.UtcNow; payment.Version = Guid.NewGuid();
            await db.SaveChangesAsync(ct);
            await Finish(payment.Id, "succeeded", null, LocalResult, ct);
            return await Read(org, payment.Id, LocalResult, ct);
        }
        await Finish(payment.Id, "failed", "CLIQ_SANDBOX_UNAVAILABLE", null, ct);
        throw Invalid("CLIQ_SANDBOX_UNAVAILABLE", "The JoPACC CliQ sandbox is not responding right now. Nothing was charged and the attempt was closed; try again later.", 503);
    }

    public async Task<CliqPaymentStatus> StatusAsync(string user, Guid id, bool reconcile, CancellationToken ct)
    {
        var c = await access.ContextAsync(user, ct) ?? throw Invalid("FORBIDDEN", "Organization membership required.", 403);
        var p = await (from pt in db.Set<PaymentTransaction>().AsNoTracking() join i in db.Set<Invoice>().AsNoTracking() on pt.InvoiceId equals i.Id
                       where pt.Id == id && pt.Provider == Provider && i.OrganizationId == c.OrganizationId select pt).SingleOrDefaultAsync(ct)
                ?? throw Invalid("NOT_FOUND", "Payment unavailable.", 404);
        string? result = null;
        if (reconcile && p.State == "pending")
        {
            Require();
            var parts = p.ProviderReference?.Split('/');
            if (p.ProviderReference is null && p.CreatedAt <= DateTimeOffset.UtcNow.AddMinutes(-AbandonAfterMinutes))
            {
                // Sandbox attempt that never got a JoPACC reference (sandbox was down): nothing was charged, close it.
                await Finish(id, "failed", "CLIQ_SANDBOX_ABANDONED", null, ct);
                return await Read(c.OrganizationId, id, null, ct);
            }
            if (parts is not { Length: 1 or 2 } || parts.Any(string.IsNullOrWhiteSpace))
                throw Invalid("CLIQ_REFERENCE_PENDING", "This attempt has no confirmed JoPACC reference. Payment support must reconcile it before a new payment can be created.", 409);
            using var response = await Pis.GetBatchAsync(parts[0], Guid.NewGuid().ToString(), ct);
            if ((int)response.StatusCode != 200)
                throw Invalid("CLIQ_STATUS_UNAVAILABLE", "JoPACC did not confirm the payment status (HTTP " + (int)response.StatusCode + ").", 502);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var status = doc.RootElement;
            if (ReadString(status, "messageId") is { } messageId && messageId != parts[0])
                throw Invalid("CLIQ_STATUS_INVALID", "JoPACC returned a different payment reference.", 502);
            if (status.TryGetProperty("instructionsInfo", out var instructions) && instructions.ValueKind == JsonValueKind.Array && instructions.GetArrayLength() > 0)
            {
                if (instructions.GetArrayLength() != 1 || parts.Length == 2 && ReadString(instructions[0], "instructionId") is { } instruction && instruction != parts[1])
                    throw Invalid("CLIQ_STATUS_INVALID", "JoPACC returned unexpected payment instructions.", 502);
                result = ReadString(instructions[0], "result");
            }
            result ??= ReadString(status, "totalResult") ?? ReadString(status, "result");
            if (string.IsNullOrWhiteSpace(result))
                throw Invalid("CLIQ_STATUS_INVALID", "JoPACC did not return a payment status.", 502);
            await Apply(id, result, ct);
        }
        return await Read(c.OrganizationId, id, result, ct);
    }

    static string? ReadString(JsonElement value, string name)
        => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() : null;

    async Task Apply(Guid id, string? result, CancellationToken ct)
    {
        if (result is null) return;
        if (Settled.Contains(result) || SettleOnAccepted && result == "Accepted") await Finish(id, "succeeded", null, result, ct);
        else if (Failed.Contains(result)) await Finish(id, "failed", "PIS_" + result.ToUpperInvariant(), result, ct);
    }

    async Task Finish(Guid id, string state, string? failure, string? result, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var p = await db.Set<PaymentTransaction>().SingleAsync(x => x.Id == id, ct);
        if (p.State != "pending") { await tx.CommitAsync(ct); return; }
        var i = await db.Set<Invoice>().SingleAsync(x => x.Id == p.InvoiceId, ct);
        var sub = await db.Set<Subscription>().Include(s => s.Entitlements).SingleAsync(s => s.Id == i.SubscriptionId, ct);
        var now = DateTimeOffset.UtcNow;
        p.State = state; p.FailureCode = failure; p.UpdatedAt = now; p.Version = Guid.NewGuid();
        if (BranchAddOns.IsAddOn(i.Number))
        {
            // Add-on: success adds the paid branches and keeps the term dates; failure never cancels the subscription.
            if (state == "succeeded")
            {
                p.ConfirmedAt = now; i.State = "paid";
                await BranchAddOns.ApplyAsync(db, sub, await db.Set<InvoiceLine>().Where(l => l.InvoiceId == i.Id && l.Position == 1).Select(l => l.Quantity).SingleAsync(ct), now, ct);
            }
            else i.State = "failed";
            i.UpdatedAt = now; i.Version = Guid.NewGuid();
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return;
        }
        if (state == "succeeded")
        {
            p.ConfirmedAt = now; i.State = "paid";
            sub.Status = await db.Set<Organization>().AnyAsync(o => o.Id == i.OrganizationId && !o.IsDeleted && o.Status == "active" && o.ApprovalStatus == "approved", ct) ? "active" : "awaiting-approval";
            // The paid term starts at confirmation and keeps the purchased length.
            var term = sub.EndDate is { } end ? end - sub.StartDate : TimeSpan.FromDays(30);
            sub.StartDate = now; sub.EndDate = now + term;
        }
        else { i.State = "failed"; sub.Status = "cancelled"; }
        i.UpdatedAt = now; i.Version = Guid.NewGuid(); sub.UpdatedAt = now; sub.Version = Guid.NewGuid();
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    async Task<CliqPaymentStatus> Read(Guid org, Guid id, string? result, CancellationToken ct)
    {
        var x = await (from p in db.Set<PaymentTransaction>().AsNoTracking() join i in db.Set<Invoice>().AsNoTracking() on p.InvoiceId equals i.Id
                       where p.Id == id && i.OrganizationId == org select new { p, i }).SingleAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var active = await db.Set<Subscription>().AsNoTracking().AnyAsync(s => s.Id == x.i.SubscriptionId && s.Status == "active" && s.StartDate <= now && s.EndDate > now, ct);
        var parts = x.p.ProviderReference?.Split('/');
        return new(id, x.p.State, result, x.p.Amount, x.p.Currency, parts?[0], parts?.Length > 1 ? parts[1] : null, active);
    }

    // JoPACC's sandbox demo payload uses the server invoice amount and a stable payment reference.
    string InitiationJson(PaymentTransaction p, Invoice i)
    {
        var amount = new { amount = p.Amount, currency = "JOD" };
        var payload = new
        {
            groupHeader = new { batchBooking = "true", numberOfTrx = "1", paymentMethod = "DOMESTIC.CLIQ", totalTrxAmount = amount, batchPurpose = "PIS.IPS.Initiation.ecom" },
            instructionsInfo = new[]
            {
                new
                {
                    trxAmount = amount,
                    identifications = new { endToEnd = "WUSOOL-" + p.Id.ToString("N") },
                    remittanceInformation = new { unstructured = new[] { i.Number } }
                }
            }
        };
        return JsonSerializer.Serialize(payload);
    }
}
