using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Wusool.Application.Catalog;

namespace Wusool.Web.AI.Assistant;

public sealed record BrainToolCall(string Name, JsonObject Arguments);
public sealed record BrainStep(string Reply, IReadOnlyList<BrainToolCall> ToolCalls)
{
    /// <summary>How the service decided (rules, grounded, intent or model) and what the model read; for telemetry only.</summary>
    public string Path { get; init; } = "model";
    public int PromptTokens { get; init; }
    public int ReusedTokens { get; init; }
    public int CompletionTokens { get; init; }
    /// <summary>Lines the service asks the site to remember for the next turn (only a pending booking). Already checked against the one allowed shape.</summary>
    public IReadOnlyList<string> Memory { get; init; } = [];
}
public sealed record BrainHealth(bool Brain, bool Stt, bool Tts);

/// <summary>Client for the local Python assistant service (tools/wusool-assistant). Loopback only.</summary>
public interface IAssistantBrain
{
    /// <param name="onSentence">When given, called with each sentence the model finishes while it is still writing the reply.</param>
    Task<BrainStep> PlanAsync(JsonObject request, CancellationToken ct, Func<string, Task>? onSentence = null);
    Task<string> TranscribeAsync(Stream audio, string contentType, string language, CancellationToken ct, string? session = null, string? op = null);
    Task<BrainHealth> HealthAsync(CancellationToken ct);
}

public sealed partial class PythonAssistantBrain(HttpClient http, IConfiguration config, CircuitBreaker? circuit = null) : IAssistantBrain
{
    internal static readonly CircuitBreaker Shared = new(TimeProvider.System);
    private readonly CircuitBreaker breaker = circuit ?? Shared;

    private Uri Endpoint(string path) =>
        new(PythonVision.LocalEndpoint(config["WusoolAssistant:Endpoint"], Wusool.Web.Configuration.AssistantAutoStart.DefaultPort), path);

    private bool Enabled => config.GetValue("WusoolAssistant:Enabled", true);

    public async Task<BrainStep> PlanAsync(JsonObject request, CancellationToken ct, Func<string, Task>? onSentence = null)
    {
        if (!Enabled) throw new ResourceFailure(503, "ASSISTANT_DISABLED", "The AI assistant is disabled by server configuration.");
        if (onSentence is not null) return await PlanStreamedAsync(request, onSentence, ct);
        using var response = await Send(() => http.PostAsync(Endpoint("/plan"), Json(request.ToJsonString()), ct), ct, countServerErrors: true);
        // The service's line for the graphics card is full: not a failure of the service, so it is not counted as one.
        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new ResourceFailure(429, "ASSISTANT_BUSY", "The assistant is busy. Try again in a moment.");
        if (!response.IsSuccessStatusCode)
            throw new ResourceFailure(503, "ASSISTANT_UNAVAILABLE", "The AI model is not available right now.");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return ToStep(document.RootElement);
    }

    /// <summary>Same plan as PlanAsync, read as lines: each finished sentence is passed on at once, the last line is the plan.</summary>
    private async Task<BrainStep> PlanStreamedAsync(JsonObject request, Func<string, Task> onSentence, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, Endpoint("/plan?stream=1")) { Content = Json(request.ToJsonString()) };
        using var response = await Send(() => http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, ct), ct, countServerErrors: true);
        if (!response.IsSuccessStatusCode)
            throw new ResourceFailure(503, "ASSISTANT_UNAVAILABLE", "The AI model is not available right now.");
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(ct), System.Text.Encoding.UTF8);
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            var kind = root.TryGetProperty("t", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            if (kind == "s" && root.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                await onSentence(text.GetString() ?? "");
            else if (kind == "final") return ToStep(root);
            else if (kind == "error")
            {
                // The service answers 200 before it knows the card is taken, so "busy" arrives as a line; it is not an outage.
                if (root.TryGetProperty("error", out var why) && why.ValueKind == JsonValueKind.String && why.GetString() == "busy")
                    throw new ResourceFailure(429, "ASSISTANT_BUSY", "The assistant is busy. Try again in a moment.");
                break;
            }
        }
        throw new ResourceFailure(503, "ASSISTANT_UNAVAILABLE", "The AI model is not available right now.");
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^(?:pending booking earliest|(?:pending|previous) booking (?:none|branch=[0-9a-fA-F-]{36}(?: service=[0-9a-fA-F-]{36})?(?: date=\d{4}-\d\d-\d\d)?(?: time=\d\d:\d\d)?(?: ask=ampm)?(?: assist=(?:yes|no))?(?: earliest)?))$")]
    private static partial System.Text.RegularExpressions.Regex PendingLine();

    private static BrainStep ToStep(JsonElement root)
    {
        var reply = root.TryGetProperty("reply", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() ?? "" : "";
        var calls = new List<BrainToolCall>();
        if (root.TryGetProperty("tool_calls", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var call in list.EnumerateArray().Take(4))
            {
                if (!call.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String) continue;
                var args = call.TryGetProperty("arguments", out var a) && a.ValueKind == JsonValueKind.Object
                    ? JsonNode.Parse(a.GetRawText()) as JsonObject ?? [] : [];
                calls.Add(new(name.GetString()!, args));
            }
        var path = root.TryGetProperty("path", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
        // The service may only ask for `pending booking ...` / `previous booking ...` lines in their exact shape, so it cannot write any other memory.
        var memory = new List<string>();
        if (root.TryGetProperty("memory", out var lines) && lines.ValueKind == JsonValueKind.Array)
            foreach (var line in lines.EnumerateArray().Take(2))
                if (line.ValueKind == JsonValueKind.String && line.GetString() is { } text && PendingLine().IsMatch(text)) memory.Add(text);
        int Tokens(string name) => root.TryGetProperty("usage", out var u) && u.ValueKind == JsonValueKind.Object
            && u.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : 0;
        return new(reply, calls)
        {
            Path = path is "rules" or "grounded" or "intent" ? path : "model", Memory = memory,
            PromptTokens = Tokens("prompt"), ReusedTokens = Tokens("reused"), CompletionTokens = Tokens("completion")
        };
    }

    public async Task<string> TranscribeAsync(Stream audio, string contentType, string language, CancellationToken ct, string? session = null, string? op = null)
    {
        if (!Enabled) throw new ResourceFailure(503, "ASSISTANT_DISABLED", "The AI assistant is disabled by server configuration.");
        // The Python service needs a Content-Length, so buffer the recording (the endpoint caps it at 2 MB).
        using var buffer = new MemoryStream();
        await audio.CopyToAsync(buffer, ct);
        using var content = new ByteArrayContent(buffer.ToArray());
        // A recognition takes a few hundred ms on a free card. Never wait for the HTTP client's 100 s default: give up at the
        // deadline (the service itself answers 504 at 15 s) and let the page retry.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        ct = deadline.Token;
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var response = await Send(() => http.PostAsync(Endpoint("/transcribe?lang=" + (language == "wake" ? "wake" : language == "ar" ? "ar" : language == "en" ? "en" : "auto") + (session is not null && op is "feed" or "finish" ? "&sid=" + session + "&op=" + op : "")), content, ct), ct);
        if (response.StatusCode == System.Net.HttpStatusCode.UnprocessableEntity)
            throw new ResourceFailure(422, "RECORDING_UNREADABLE", "The recording could not be read. Try speaking again.");
        if (response.StatusCode == System.Net.HttpStatusCode.GatewayTimeout)
            throw new ResourceFailure(504, "SPEECH_TIMEOUT", "Speech recognition is busy. Try again in a moment.");
        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new ResourceFailure(429, "SPEECH_BUSY", "Speech recognition is busy. Try again in a moment.");
        if (!response.IsSuccessStatusCode)
            throw new ResourceFailure(503, "SPEECH_UNAVAILABLE", "Speech recognition is not available. You can type instead.");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return document.RootElement.TryGetProperty("text", out var text) ? text.GetString() ?? "" : "";
    }

    public async Task<BrainHealth> HealthAsync(CancellationToken ct)
    {
        if (!Enabled) return new(false, false, false);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(4));
            using var response = await http.GetAsync(Endpoint("/health"), timeout.Token);
            if (!response.IsSuccessStatusCode) return new(false, false, false);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            bool Flag(string name) => document.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
            return new(Flag("brain"), Flag("stt"), Flag("tts"));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new(false, false, false);
        }
    }

    private static StringContent Json(string json) => new(json, System.Text.Encoding.UTF8, "application/json");

    /// <summary>One attempt through the circuit breaker. A missing speech or voice engine is an answer, not an outage,
    /// so only /plan counts server errors against the service.</summary>
    private async Task<HttpResponseMessage> Send(Func<Task<HttpResponseMessage>> send, CancellationToken ct, bool countServerErrors = false)
    {
        if (!breaker.TryEnter())
        {
            AssistantMetrics.Add("service.skipped_while_down");
            throw new ResourceFailure(503, "ASSISTANT_UNAVAILABLE", "The local AI assistant service is not responding.");
        }
        try
        {
            var response = await send();
            if (countServerErrors && (int)response.StatusCode >= 500) breaker.Failed();
            else breaker.Succeeded();
            return response;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            breaker.Abandoned();
            throw;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            breaker.Failed();
            AssistantMetrics.Add("service.unreachable");
            throw new ResourceFailure(503, "ASSISTANT_UNAVAILABLE", "The local AI assistant service is not running.");
        }
    }
}
