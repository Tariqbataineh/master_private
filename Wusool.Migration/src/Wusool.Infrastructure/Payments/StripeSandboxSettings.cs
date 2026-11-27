using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Infrastructure.Payments;

public sealed class StripeSandboxSettings(IConfiguration config, IHostEnvironment env)
{
    // Sandbox payments are allowed in Development, or on any host that explicitly opts in with
    // Payments:AllowSandboxInProduction. Either way only test keys are accepted, so no real money moves.
    public static bool SandboxHostingAllowed(IConfiguration config, IHostEnvironment env) =>
        env.IsDevelopment() || config.GetValue<bool>("Payments:AllowSandboxInProduction");

    public bool Ready => config.GetValue<bool>("Stripe:Enabled")
        && config["Stripe:Mode"] == "Sandbox"
        && SandboxHostingAllowed(config, env)
        && config["Stripe:SecretKey"]?.StartsWith("sk_test_", StringComparison.Ordinal) == true
        && config["Stripe:PublishableKey"]?.StartsWith("pk_test_", StringComparison.Ordinal) == true
        && config["Stripe:WebhookSecret"]?.StartsWith("whsec_", StringComparison.Ordinal) == true
        && config["Stripe:AccountId"]?.StartsWith("acct_", StringComparison.Ordinal) == true
        && Uri.TryCreate(config["Stripe:PublicOrigin"], UriKind.Absolute, out var origin)
        && origin.Scheme == "https" && origin.AbsolutePath == "/"
        && origin.UserInfo == "" && origin.Query == "" && origin.Fragment == "";

    public void Require()
    {
        if (!Ready) throw new ResourceFailure(503, "STRIPE_SANDBOX_UNCONFIGURED",
            "Configure Stripe Sandbox test credentials, AccountId and HTTPS PublicOrigin (Development, or Payments:AllowSandboxInProduction). No payment was confirmed.");
    }
    public string SecretKey { get { Require(); return config["Stripe:SecretKey"]!; } }
    public string WebhookSecret { get { Require(); return config["Stripe:WebhookSecret"]!; } }
    public string AccountId { get { Require(); return config["Stripe:AccountId"]!; } }
    public string Origin { get { Require(); return config["Stripe:PublicOrigin"]!.TrimEnd('/'); } }

    // Stripe cannot present some invoice currencies (e.g. JOD). When Stripe:ChargeCurrency is set,
    // the card is charged in that currency using the explicit fixed rate Stripe:ChargeRate:{INVOICE}.
    // Invoices, payments and plan prices stay in their original currency.
    public (string Currency, decimal Amount) ChargeFor(decimal amount, string invoiceCurrency)
    {
        var target = config["Stripe:ChargeCurrency"]?.Trim().ToUpperInvariant();
        var source = invoiceCurrency.ToUpperInvariant();
        if (string.IsNullOrEmpty(target) || target == source) return (source, amount);
        if (!decimal.TryParse(config["Stripe:ChargeRate:" + source], System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var rate) || rate <= 0)
            throw new ResourceFailure(503, "STRIPE_CHARGE_RATE_MISSING",
                "Configure Stripe:ChargeRate:" + source + " to charge " + source + " invoices in " + target + ". No payment was created.");
        return (target, Math.Round(amount * rate, 2, MidpointRounding.AwayFromZero));
    }
}

public interface IStripeBillingDatabaseGuard { void Require(); }

// Sandbox rows are persisted in the existing Wusool_Dev database, explicitly marked
// by StripeBilling as StripeSandbox / stripe-sandbox. This guard must never permit
// live Stripe keys or production hosting against the development database.
public sealed class StripeBillingDatabaseGuard(
    WusoolDbContext db, IConfiguration config, IHostEnvironment env,
    StripeSandboxSettings settings) : IStripeBillingDatabaseGuard
{
    public void Require()
    {
        settings.Require();
        var connection = db.Database.GetConnectionString();
        if (string.IsNullOrWhiteSpace(connection))
            throw new ResourceFailure(503, "STRIPE_DATABASE_NOT_CONFIGURED", "Billing database connection is missing.");

        SqlConnectionStringBuilder cs;
        try { cs = new SqlConnectionStringBuilder(connection); }
        catch (ArgumentException)
        {
            throw new ResourceFailure(503, "STRIPE_DATABASE_INVALID", "Billing database configuration is invalid.");
        }

        // Test credentials are mandatory everywhere: live keys can never reach this code path.
        if (!db.Database.IsSqlServer()
            || !string.Equals(config["Stripe:Mode"], "Sandbox", StringComparison.Ordinal)
            || config["Stripe:SecretKey"]?.StartsWith("sk_test_", StringComparison.Ordinal) != true)
            throw new ResourceFailure(503, "STRIPE_DATABASE_GUARD", "Stripe payments are sandbox-only and require test credentials.");
        // Development stays pinned to the approved local Wusool_Dev database; a host that opted in to
        // sandbox payments (Payments:AllowSandboxInProduction) uses its own configured database.
        if (env.IsDevelopment() && (!string.Equals(cs.InitialCatalog, "Wusool_Dev", StringComparison.OrdinalIgnoreCase)
            || !cs.IntegratedSecurity
            || !new[] { ".", "DESKTOP-D59CRII", "localhost", "(local)" }.Contains(cs.DataSource, StringComparer.OrdinalIgnoreCase)))
            throw new ResourceFailure(503, "STRIPE_DATABASE_GUARD",
                "In Development, Stripe test payments use only the approved local Wusool_Dev database.");
        if (!env.IsDevelopment() && !StripeSandboxSettings.SandboxHostingAllowed(config, env))
            throw new ResourceFailure(503, "STRIPE_DATABASE_GUARD", "Sandbox payments are not enabled on this host.");
    }
}
