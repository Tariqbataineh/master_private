using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Wusool.Infrastructure.Payments;

// Implement only after the provider supplies its security profile. Never accept these from a browser.
public interface IPisRequestSecurity
{
    Task<PisSecurityHeaders> AuthorizeAsync(HttpMethod method, Uri uri, ReadOnlyMemory<byte> exactBody, string idempotencyKey, string interactionId, CancellationToken ct);
}
public sealed record PisSecurityHeaders(string Authorization, string GatewayApiKey, string JwsSignature);
public sealed class UnconfiguredPisRequestSecurity : IPisRequestSecurity
{
    public Task<PisSecurityHeaders> AuthorizeAsync(HttpMethod method, Uri uri, ReadOnlyMemory<byte> exactBody, string idempotencyKey, string interactionId, CancellationToken ct)
        => throw new InvalidOperationException("PIS_SECURITY_PROFILE_UNCONFIGURED: provider authorization and JWS profile required.");
}

// Transport only: a successful initiation/status HTTP response is NOT proof of settlement.
// No public payment endpoint is enabled until consent, billing authority and settlement contracts are approved.
public sealed class PisPaymentGatewayClient
{
    private readonly HttpClient http;
    private readonly IConfiguration configuration;
    private readonly IPisRequestSecurity security;
    public PisPaymentGatewayClient(HttpClient httpClient, IConfiguration configuration, IPisRequestSecurity? security = null)
    { http = httpClient; this.configuration = configuration; this.security = security ?? new UnconfiguredPisRequestSecurity(); }

    public Task<HttpResponseMessage> InitiateAsync(string serverAuthoredJson, string idempotencyKey, string interactionId, CancellationToken ct = default)
    {
        Enabled();
        if (Encoding.UTF8.GetByteCount(serverAuthoredJson) > 65536) throw new ArgumentException("PIS request exceeds the application limit.");
        using var document = JsonDocument.Parse(serverAuthoredJson);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 2 ||
            !root.TryGetProperty("groupHeader", out var header) || header.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("instructionsInfo", out var items) || items.ValueKind != JsonValueKind.Array || items.GetArrayLength() == 0)
            throw new ArgumentException("PIS requires groupHeader and nonempty instructionsInfo. Provider-specific nested validation is required before enabling checkout.");
        return Send(HttpMethod.Post, "PIS/initiation", Encoding.UTF8.GetBytes(serverAuthoredJson), idempotencyKey, interactionId, ct);
    }
    public Task<HttpResponseMessage> GetInstructionAsync(string messageId, string instructionId, string idempotencyKey, string interactionId, CancellationToken ct = default)
    {
        Enabled(); Identifier(messageId); Identifier(instructionId);
        return Send(HttpMethod.Get, "PIS/initiation/" + Uri.EscapeDataString(messageId) + "/" + Uri.EscapeDataString(instructionId), [], idempotencyKey, interactionId, ct);
    }
    public Task<HttpResponseMessage> GetBatchAsync(string messageId, string interactionId, CancellationToken ct = default)
    {
        Enabled(); Identifier(messageId);
        return Send(HttpMethod.Get, "PIS/initiation/" + Uri.EscapeDataString(messageId), [], interactionId, interactionId, ct);
    }
    // Retain source compatibility, but never trust caller-supplied signatures or assume Bearer semantics.
    public Task<HttpResponseMessage> InitiatePaymentAsync(string requestJson, string accessToken, string apiKey, string jwsSignature, string idempotencyKey, CancellationToken cancellationToken = default)
    { Enabled(); throw new InvalidOperationException("PIS_LEGACY_AUTH_UNSUPPORTED: use server-authored requests and a provider-approved IPisRequestSecurity implementation."); }

    private void Enabled()
    { if (!configuration.GetValue<bool>("PisPaymentGateway:Enabled")) throw new InvalidOperationException("PIS payment gateway is disabled."); }
    private static void Identifier(string value)
    { if (string.IsNullOrWhiteSpace(value) || value.Length > 100 || value.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_'))) throw new ArgumentException("Invalid PIS identifier."); }
    private static string SafeHeader(string value)
    { if (string.IsNullOrWhiteSpace(value) || value.Length > 16384 || value.Any(c => c < 32 || c > 126)) throw new InvalidOperationException("PIS header is missing or invalid."); return value; }
    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, byte[] body, string key, string interaction, CancellationToken ct)
    {
        Identifier(key); Identifier(interaction);
        var root = http.BaseAddress;
        if (root is null || root.Scheme != "https" || !string.IsNullOrEmpty(root.UserInfo) || !string.IsNullOrEmpty(root.Query) || !string.IsNullOrEmpty(root.Fragment) || !root.AbsolutePath.EndsWith('/'))
            throw new InvalidOperationException("PIS requires a configured HTTPS base URI ending in slash.");
        var uri = new Uri(root, path);
        using var request = new HttpRequestMessage(method, uri);
        if (security is JoPaccSandboxRequestSecurity sandbox && sandbox.Allows(uri))
        {
            if (method == HttpMethod.Post) request.Headers.Add("x-idempotency-key", key);
        }
        else
        {
            var signed = await security.AuthorizeAsync(method, uri, body, key, interaction, ct);
            request.Headers.Authorization = AuthenticationHeaderValue.Parse(SafeHeader(signed.Authorization));
            request.Headers.Add("x-Gateway-APIKey", SafeHeader(signed.GatewayApiKey));
            request.Headers.Add("x-jws-signature", SafeHeader(signed.JwsSignature));
            request.Headers.Add("x-idempotency-key", key);
        }
        request.Headers.Add("x-interactions-id", interaction);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (method == HttpMethod.Post) { request.Content = new ByteArrayContent(body); request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" }; }
        // No automatic retries after uncertain financial delivery. Reconcile by durable identifiers.
        var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if ((int)response.StatusCode is >= 300 and <= 399) { response.Dispose(); throw new HttpRequestException("PIS_REDIRECT_REJECTED"); }
        return response; // Caller must dispose, bound/validate response and never equate acceptance with settlement.
    }
}
