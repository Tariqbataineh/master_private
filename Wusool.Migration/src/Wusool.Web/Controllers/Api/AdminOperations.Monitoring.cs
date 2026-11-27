using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text.Json;
using Wusool.Application.Catalog;
using Wusool.Domain.Catalog;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Catalog;
using Wusool.Domain.Schema.Communication;
namespace Wusool.Web.Controllers.Api;
// Monitoring endpoints used by Error Center and System Health (kept when the builder pages were retired).
public sealed partial class AdminOperationsController
{
 bool PhysicalSchemaModelMismatch(){using var physical=new Wusool.Infrastructure.Persistence.WusoolDbContextFactory().CreateDbContext(db.Uses136Compatibility?["--136-final"]:[]);return physical.Database.HasPendingModelChanges();}
 [HttpGet("/api/admin/runtime-incidents")]public Task<IActionResult> Incidents([FromQuery]int page=1,CancellationToken ct=default)=>Run(async()=>{Page(page);var q=db.Set<RuntimeIncident>().AsNoTracking();return new{total=await q.CountAsync(ct),page,items=await q.OrderByDescending(i=>i.OccurredAt).ThenBy(i=>i.Id).Skip((page-1)*100).Take(100).Select(i=>new{i.Id,i.CorrelationId,i.Code,i.Route,i.OccurredAt,i.ResolvedAt,i.Version}).ToListAsync(ct)};},"page");
 private sealed record ResolveInput(IReadOnlyList<ReadItem> Items,string Reason);
 [HttpPost("/api/admin/runtime-incidents/resolve"),RequestSizeLimit(65536)]public Task<IActionResult> Resolve(JsonElement body,CancellationToken ct)=>Run(async()=>{var input=ManagementController.Input<ResolveInput>(body);if(input.Items.Count is <1 or >500||input.Items.Any(i=>i is null)||input.Items.Select(i=>i.Id).Distinct().Count()!=input.Items.Count||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>2000)throw Invalid("Select 1–500 incidents and provide a resolution reason.");var keys=input.Items.Select(i=>i.Id).ToArray();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var rows=await db.Set<RuntimeIncident>().Where(i=>keys.Contains(i.Id)).ToListAsync(ct);if(rows.Count!=keys.Length)throw Missing();var versions=input.Items.ToDictionary(i=>i.Id,i=>i.Version);if(rows.Any(i=>i.Version!=versions[i.Id]))throw new ResourceFailure(412,"CONFLICT","Incident state changed.");foreach(var i in rows){i.ResolvedAt??=DateTimeOffset.UtcNow;Audit("mark-incident-resolved","runtime-incident",i.Id.ToString(),input.Reason);}await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new{updated=rows.Count};});
 private sealed record HealthComponent(string Id, string Name, string Status, string Message);

 [HttpGet("/api/admin/portal/health")]
 public Task<IActionResult> Health(CancellationToken ct) => Run(async () =>
 {
  var connected = await db.Database.CanConnectAsync(ct);
  var sql = db.Database.IsSqlServer();
  var pending = connected && sql ? (await db.Database.GetPendingMigrationsAsync(ct)).Count() : (int?)null;
  var mismatch = sql ? PhysicalSchemaModelMismatch() : (bool?)null;
  var providers = await Task.WhenAll(ProbeSmtp(ct), ProbeStripe(ct), ProbeLocalAi(ct));
  HealthComponent[] components = [
   new("database", "Database connectivity", connected ? "healthy" : "unavailable", "SQL connection check"),
   new("schema", "SQL schema", pending == 0 && mismatch == false ? "healthy" : "unverified",
       pending.HasValue ? $"Pending migrations: {pending}; model mismatch: {(mismatch == true ? "yes" : "no")}" : "SQL migration state unavailable"),
   ..providers
  ];
  return new { databaseReachable = connected, provider = db.Database.ProviderName, checkedAt = DateTimeOffset.UtcNow,
   pendingMigrations = pending, modelMismatch = mismatch, externalProviders = "checked", components };
 });

 private async Task<HealthComponent> ProbeSmtp(CancellationToken ct)
 {
  var services = HttpContext.RequestServices;
  var config = services.GetRequiredService<IConfiguration>();
  if (!services.GetRequiredService<Wusool.Application.Profiles.IRegistrationEmail>().IsConfigured)
   return new("email", "Email server", "unconfigured", "SMTP or the public email origin is missing");
  using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
  timeout.CancelAfter(TimeSpan.FromSeconds(4));
  using var client = new System.Net.Sockets.TcpClient();
  try
  {
   await client.ConnectAsync(config["RegistrationEmail:Host"]!, config.GetValue<int>("RegistrationEmail:Port"), timeout.Token);
   return new("email", "Email server", "healthy", "SMTP port reachable; delivery and credentials were not tested");
  }
  catch (Exception e) when (e is System.Net.Sockets.SocketException || (e is OperationCanceledException && !ct.IsCancellationRequested))
  {
   return new("email", "Email server", "unavailable", "Could not reach the configured SMTP port");
  }
 }

 private async Task<HealthComponent> ProbeStripe(CancellationToken ct)
 {
  var services = HttpContext.RequestServices;
  if (!services.GetRequiredService<Wusool.Infrastructure.Payments.StripeSandboxSettings>().Ready)
   return new("payments", "Stripe sandbox", "unconfigured", "Sandbox settings are incomplete or disabled");
  if (services.GetRequiredService<Wusool.Infrastructure.Payments.IStripeSandboxGateway>()
      is not Wusool.Infrastructure.Payments.StripeSandboxGateway gateway)
   return new("payments", "Stripe sandbox", "unverified", "Account verification is unavailable for this gateway");
  using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
  timeout.CancelAfter(TimeSpan.FromSeconds(5));
  try
  {
   await gateway.VerifyAccountAsync(timeout.Token);
   return new("payments", "Stripe sandbox", "healthy", "Sandbox account verified without creating a payment");
  }
  catch (Exception e) when (e is Stripe.StripeException or HttpRequestException or ResourceFailure ||
                              (e is OperationCanceledException && !ct.IsCancellationRequested))
  {
   return new("payments", "Stripe sandbox", "unavailable", "Sandbox account verification failed");
  }
 }

 private async Task<HealthComponent> ProbeLocalAi(CancellationToken ct)
 {
  var config = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
  if (!config.GetValue<bool>("Ollama:Enabled"))
   return new("ai", "Local AI", "unconfigured", "Ollama is disabled");
  if (!Uri.TryCreate(config["Ollama:Endpoint"] ?? "http://127.0.0.1:11434", UriKind.Absolute, out var endpoint)
      || !endpoint.IsLoopback || endpoint.Scheme != "http" || endpoint.Port != 11434
      || endpoint.UserInfo.Length != 0 || endpoint.AbsolutePath != "/" || endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0)
   return new("ai", "Local AI", "unconfigured", "The Ollama endpoint must be local");
  using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
  timeout.CancelAfter(TimeSpan.FromSeconds(4));
  using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });
  try
  {
   using var response = await client.GetAsync(new Uri(endpoint, "/api/tags"), timeout.Token);
   response.EnsureSuccessStatusCode();
   using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
   var present = json.RootElement.TryGetProperty("models", out var models) && models.ValueKind == JsonValueKind.Array
     && models.EnumerateArray().Any(model => model.TryGetProperty("name", out var name)
        && name.GetString() == Wusool.Web.AI.OllamaVision.Model);
   return present
    ? new("ai", "Local AI", "healthy", "Ollama reachable and the required Gemma model is installed")
    : new("ai", "Local AI", "unavailable", "Required Gemma model was not found");
  }
  catch (Exception e) when (e is HttpRequestException or JsonException ||
                              (e is OperationCanceledException && !ct.IsCancellationRequested))
  {
   return new("ai", "Local AI", "unavailable", "Could not verify the local Ollama service");
  }
 }
}
