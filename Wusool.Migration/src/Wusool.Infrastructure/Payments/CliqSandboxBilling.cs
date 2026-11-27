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

    public Task<PisSecurityHeaders> AuthorizeAsync(HttpMethod method, Uri uri, ReadOnlyMemory<byte> exactBody, string idempotencyKey, string interactionId, CancellationToken ct)
    {
        if (!Applies(config, env) || uri.Host != SandboxHost)
            throw new InvalidOperationException("PIS_SANDBOX_ONLY: sandbox security is restricted to sandbox hosting and the JoPACC developer sandbox.");
        var key = config["PisPaymentGateway:ApiKey"];
        return Task.FromResult(new PisSecurityHeaders("Bearer sandbox", string.IsNullOrWhiteSpace(key) ? "sandbox" : key, "sandbox"));
    }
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
    const string Origin = "cliq-sandbox";
    static readonly string[] Settled = ["AcceptedSettlementCompleted", "AcceptedCreditSettlementCompleted"];
    static readonly string[] Failed = ["Rejected", "Cancelled", "PaymentCancelled"];

    public bool Ready => config.GetValue<bool>("PisPaymentGateway:Enabled") && JoPaccSandboxRequestSecurity.Applies(config, env)
        && !string.IsNullOrWhiteSpace(config["PisPaymentGateway:CreditorIban"]) && !string.IsNullOrWhiteSpace(config["PisPaymentGateway:CreditorName"]);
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
                if (existing.ProviderReference is not null) return await StatusAsync(user, command, true, ct);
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
                if (existing.ProviderReference is not null) return await StatusAsync(user, command, true, ct);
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

    async Task<CliqPaymentStatus> InitiateAsync(Guid org, Guid command, CancellationToken ct)
    {
        var payment = await db.Set<PaymentTransaction>().SingleAsync(p => p.Id == command, ct);
        var inv = await db.Set<Invoice>().AsNoTracking().SingleAsync(i => i.Id == payment.InvoiceId, ct);
        var body = InitiationJson(payment, inv);
        using var response = await Pis.InitiateAsync(body, "wusool-cliq-" + command.ToString("N"), Guid.NewGuid().ToString("N"), ct);
        var raw = await response.Content.ReadAsStringAsync(ct);
        if ((int)response.StatusCode != 201)
        {
            // Uncertain delivery stays pending for reconciliation; a definite 4xx rejection fails the payment.
            if ((int)response.StatusCode is >= 400 and < 500) await Finish(payment.Id, "failed", "PIS_HTTP_" + (int)response.StatusCode, null, ct);
            throw Invalid("CLIQ_INITIATION_FAILED", "JoPACC did not accept the payment initiation (HTTP " + (int)response.StatusCode + "). No success is confirmed.", 502);
        }
        using var doc = JsonDocument.Parse(raw);
        var messageId = doc.RootElement.GetProperty("messageId").GetString();
        var first = doc.RootElement.GetProperty("instructionsInfo")[0];
        var instructionId = first.GetProperty("instructionId").GetString();
        var result = doc.RootElement.TryGetProperty("totalResult", out var tr) ? tr.GetString() : first.TryGetProperty("result", out var r) ? r.GetString() : null;
        if (string.IsNullOrWhiteSpace(messageId) || string.IsNullOrWhiteSpace(instructionId)) throw Invalid("CLIQ_RESPONSE_INVALID", "JoPACC returned no payment identifiers.", 502);
        payment.ProviderReference = messageId + "/" + instructionId; payment.UpdatedAt = DateTimeOffset.UtcNow; payment.Version = Guid.NewGuid();
        await db.SaveChangesAsync(ct);
        await Apply(payment.Id, result, ct);
        return await Read(org, command, result, ct);
    }

    public async Task<CliqPaymentStatus> StatusAsync(string user, Guid id, bool reconcile, CancellationToken ct)
    {
        var c = await access.ContextAsync(user, ct) ?? throw Invalid("FORBIDDEN", "Organization membership required.", 403);
        var p = await (from pt in db.Set<PaymentTransaction>().AsNoTracking() join i in db.Set<Invoice>().AsNoTracking() on pt.InvoiceId equals i.Id
                       where pt.Id == id && pt.Provider == Provider && i.OrganizationId == c.OrganizationId select pt).SingleOrDefaultAsync(ct)
                ?? throw Invalid("NOT_FOUND", "Payment unavailable.", 404);
        string? result = null;
        if (reconcile && p.State == "pending" && p.ProviderReference is { } reference)
        {
            Require();
            var parts = reference.Split('/');
            using var response = await Pis.GetInstructionAsync(parts[0], parts[1], "wusool-cliq-st-" + Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), ct);
            if ((int)response.StatusCode == 200)
            {
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                result = doc.RootElement.TryGetProperty("totalResult", out var tr) ? tr.GetString() : null;
                await Apply(id, result, ct);
            }
        }
        return await Read(c.OrganizationId, id, result, ct);
    }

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

    // Server-authored ISO 20022 initiation (JOF PIS v0.4.3). The organization pays Wusool's configured
    // creditor account; amount and currency come only from the server invoice.
    string InitiationJson(PaymentTransaction p, Invoice i)
    {
        var amount = new { amount = p.Amount, currency = "JOD" };
        var payload = new
        {
            groupHeader = new { batchBooking = "false", numberOfTrx = "1", paymentMethod = "DOMESTIC.CLIQ", totalTrxAmount = amount, batchPurpose = "PIS.IPS.Initiation.ecom" },
            instructionsInfo = new[]
            {
                new
                {
                    trxAmount = amount,
                    clearingChannel = "RTGS",
                    localInstrument = "CLIQ",
                    serviceLevel = "EXPRESS",
                    categoryPurpose = "SUPP",
                    identifications = new { endToEnd = "wusool-" + p.Id.ToString("N"), SOSPId = "wusool-" + i.Id.ToString("N") },
                    involvedParties = new[] { new { involvedPartyType = "cdtr", involvedParty = new { enName = config["PisPaymentGateway:CreditorName"]!, address = new { addresslines = new[] { "Wusool" }, city = "Amman", state = "Amman", postcode = "11118", countryInfo = new { countryCode = "JO", countryName = "Jordan" } } } } },
                    accounts = new[] { new { mainRoute = new { schema = "IBAN", address = config["PisPaymentGateway:CreditorIban"]! }, accountType = "cdtrAcct" } },
                    agents = new[] { new { agentType = "cdtrAgt", agent = new { agentIdentification = new { schema = "BIC", address = config["PisPaymentGateway:CreditorBic"] ?? "CBJOJOAX" }, enName = config["PisPaymentGateway:CreditorBankName"] ?? "Creditor bank" } } },
                    remittanceInformation = new { unstructured = new[] { i.Number } },
                    trxPresDateTime = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
                }
            }
        };
        return JsonSerializer.Serialize(payload);
    }
}
