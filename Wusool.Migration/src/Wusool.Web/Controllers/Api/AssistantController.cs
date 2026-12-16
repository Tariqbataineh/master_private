using System.Globalization;
using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Security;
using Wusool.Infrastructure.Persistence;
using Wusool.Web.AI.Assistant;
using Wusool.Web.Authentication;

namespace Wusool.Web.Controllers.Api;

/// <summary>
/// Wusool AI assistant. The model (local Python service) only chooses tools; every tool runs here through
/// the existing application services with the caller's identity and role. Changes need a signed confirmation.
/// </summary>

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class AssistantController(IAssistantBrain brain, AssistantTools tools, TimeProvider clock, IAuthenticationTelemetry audit, WusoolDbContext db, ILogger<AssistantController> logger) : ApiControllerBase
{
    private const int MaxRounds = 4;
    private static readonly System.Text.Json.JsonSerializerOptions ToolJson = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static string DescribeResult(JsonObject result)
    {
        var json = result.ToJsonString(ToolJson);
        if (json.Length <= 5500) return json;
        var bounded = new JsonObject();
        foreach (var (key, value) in result)
            if (value?.ToJsonString(ToolJson).Length is <= 1000)
                bounded[key] = value?.DeepClone();
        return bounded.ToJsonString(ToolJson);
    }

    public sealed record HistoryItem(string? Role, string? Content);
    public sealed record Location(double Latitude, double Longitude);
    public sealed record TurnInput(string? Text, string? Language, IReadOnlyList<HistoryItem>? History, string? Memory, string? Page, Location? Location, string? PageContext = null, string? Choice = null);
    public sealed record ConfirmInput(string? Token, string? Language);
    public sealed record SpeakInput(string? Text, string? Language);

    private AssistantUser CurrentUser(string? language, Location? location)
    {
        var signedIn = User.Identity?.IsAuthenticated == true;
        var id = signedIn ? User.FindFirstValue(ClaimTypes.NameIdentifier) : null;
        var role = id is null ? "" : User.FindFirstValue(ClaimTypes.Role) ?? "";
        var name = id is null ? "" : User.FindFirstValue(ClaimTypes.GivenName) ?? User.Identity?.Name ?? "";
        if (name.Contains('@')) name = "";
        var valid = location is { Latitude: >= -90 and <= 90, Longitude: >= -180 and <= 180 };
        return new(id, role, name.Length > 60 ? name[..60] : name, language == "ar",
            valid ? location!.Latitude : null, valid ? location!.Longitude : null);
    }

    /// <summary>The name saved in the caller's own profile (the sign-in claims carry only the e-mail). Read for the caller's id only; empty when there is none.</summary>
    private async Task<AssistantUser> WithProfileName(AssistantUser user, CancellationToken ct)
    {
        if (!user.SignedIn || user.Id is null || user.Name.Length > 0) return user;
        var name = await db.UserProfiles.AsNoTracking().Where(p => p.UserId == user.Id).Select(p => p.Name).FirstOrDefaultAsync(ct) ?? "";
        name = name.Trim();
        if (name.Length == 0 || name.Contains('@')) return user;
        return user with { Name = name.Length > 60 ? name[..60] : name };
    }

    [AllowAnonymous, HttpGet("/api/assistant/session")]
    public async Task<IActionResult> Session(CancellationToken ct)
    {
        var user = await WithProfileName(CurrentUser(null, null), ct);
        var health = await brain.HealthAsync(ct);
        return Ok(new { signedIn = user.SignedIn, role = user.Role, name = user.Name, brain = health.Brain, stt = health.Stt, tts = health.Tts });
    }

    [AllowAnonymous, HttpPost("/api/assistant/turn"), EnableRateLimiting("assistant"), RequestSizeLimit(64_000)]
    public Task<IActionResult> Turn(TurnInput input, CancellationToken ct) => RunTurn(input, null, ct);

    /// <summary>The same turn, as lines: {"t":"s","text":...} for each sentence of the reply as soon as the model has written it,
    /// then {"t":"final","data":...} with exactly what /turn returns. A turn with nothing to say early (or one refused
    /// before it starts) answers like /turn, as plain JSON, so a caller must look at the content type.</summary>
    [AllowAnonymous, HttpPost("/api/assistant/turn/stream"), EnableRateLimiting("assistant"), RequestSizeLimit(64_000)]
    public async Task<IActionResult> TurnStream(TurnInput input, CancellationToken ct)
    {
        var started = false;
        async Task Write(object line)
        {
            if (!started)
            {
                started = true;
                Response.ContentType = "application/x-ndjson; charset=utf-8";
                Response.Headers.CacheControl = "no-store";
                Response.Headers["X-Accel-Buffering"] = "no";
            }
            await Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(line) + "\n", ct);
            await Response.Body.FlushAsync(ct);
        }
        // "d": what was just sent was a lead-in to a tool call or a reply that failed a check, so it is not the answer.
        var result = await RunTurn(input, sentence => Write(new { t = "s", text = sentence }), ct, () => Write(new { t = "d" }));
        if (!started) return result;
        if (result is ObjectResult { StatusCode: null or 200, Value: { } value })
            await Write(new { t = "final", data = value });
        else
            await Write(new { t = "error" });
        return new EmptyResult();
    }

    private async Task<IActionResult> RunTurn(TurnInput input, Func<string, Task>? onSentence, CancellationToken ct, Func<Task>? onDiscard = null)
    {
        var text = input.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 800)
            return Problem(400, "VALIDATION_ERROR", "Say or type a request of up to 800 characters.");
        // The language of the words actually said wins over the page language.
        var hasArabic = System.Text.RegularExpressions.Regex.IsMatch(text, @"[؀-ۿ]");
        var hasLatin = System.Text.RegularExpressions.Regex.IsMatch(text, "[A-Za-z]{3,}");
        var arabic = hasArabic && !hasLatin || (hasArabic == hasLatin && input.Language == "ar");
        var user = await WithProfileName(CurrentUser(arabic ? "ar" : "en", input.Location), ct);
        var offered = tools.For(user);
        var choice = tools.ReadChoice(user, input.Choice);
        var choiceToken = choice is null ? null : input.Choice;

        var messages = new JsonArray();
        foreach (var item in (input.History ?? []).Where(h => h.Role is "user" or "assistant" && !string.IsNullOrWhiteSpace(h.Content)).TakeLast(12))
            messages.Add(new JsonObject { ["role"] = item.Role, ["content"] = item.Content!.Length > 1500 ? item.Content[..1500] : item.Content });
        messages.Add(new JsonObject { ["role"] = "user", ["content"] = text });

        var memory = new List<string>();
        // One entry per line: the turn's memory is cut by line count, and one long entry would be cut from its newest end.
        if (!string.IsNullOrWhiteSpace(input.Memory))
            memory.AddRange((input.Memory.Length > 1500 ? input.Memory[^1500..] : input.Memory).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        var cards = new List<JsonObject>();
        var actions = new List<JsonObject>();
        var reply = "";
        var awaitingConfirmation = false;
        var challenged = false;
        AssistantMetrics.Touch(user.Id, clock.GetUtcNow());
        // One line per turn for operations: ids, routes, timings and counts only, never what was said or returned.
        var started = Stopwatch.GetTimestamp();
        var paths = new List<string>();
        var used = new List<string>();
        double planMs = 0, toolMs = 0;
        int promptTokens = 0, reusedTokens = 0, completionTokens = 0;
        void Trace(string status)
        {
            var total = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            RecordLatency("turn", total, status == "ok");
            AssistantMetrics.Add("turn." + status);
            foreach (var path in paths) AssistantMetrics.Add("path." + path);
            AssistantMetrics.Add("tokens.prompt", promptTokens);
            AssistantMetrics.Add("tokens.reused", reusedTokens);
            AssistantMetrics.Add("tokens.completion", completionTokens);
            AssistantMetrics.Add("tools.not_offered", used.Count(name => name == "not-offered"));
            logger.LogInformation("Assistant turn {CorrelationId} role {Role} status {Status} paths {Paths} tools {Tools} planMs {PlanMs:F0} toolMs {ToolMs:F0} totalMs {TotalMs:F0} tokens {Prompt}/{Reused}/{Completion}",
                HttpContext.TraceIdentifier, user.Role, status, string.Join(',', paths), string.Join(',', used), planMs, toolMs, total, promptTokens, reusedTokens, completionTokens);
        }

        try
        {
            for (var round = 0; round < MaxRounds; round++)
            {
                var today = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(), "Asia/Amman");
                var planStarted = Stopwatch.GetTimestamp();
                var spoken = false;
                Func<string, Task>? heard = onSentence is null ? null : sentence => { spoken = true; return onSentence(sentence); };
                BrainStep step;
                try
                {
                step = await Measure("plan", () => brain.PlanAsync(new JsonObject
                {
                    ["messages"] = messages.DeepClone(),
                    ["tools"] = AssistantTools.Describe(offered, user),
                    ["language"] = arabic ? "ar" : "en",
                    ["context"] = new JsonObject
                    {
                        ["role"] = user.Role, ["name"] = user.Name, ["page"] = PagePath(input.Page), ["pageContext"] = CleanContext(input.PageContext),
                        ["today"] = today.ToString("yyyy-MM-dd (dddd)", CultureInfo.InvariantCulture),
                        ["jordanNow"] = today.ToString("O", CultureInfo.InvariantCulture),
                        ["memory"] = string.Join("\n", memory.TakeLast(12)), ["choice"] = choice?.DeepClone()
                    }
                }, ct, heard));
                }
                // The model went busy or away after tools already ran: keep what they produced (a confirmation card above all)
                // and answer with the default line, instead of throwing the turn away.
                catch (ResourceFailure e) when (e.Status is 429 or 503 && (cards.Count > 0 || actions.Count > 0))
                {
                    AssistantMetrics.Add("plan.failed_after_tools");
                    if (spoken && onDiscard is not null) await onDiscard();
                    break;
                }
                planMs += Stopwatch.GetElapsedTime(planStarted).TotalMilliseconds;
                paths.Add(step.Path);
                // Sentences already sent are only the answer if this round ends the turn and its reply passes the check below.
                if (spoken && onDiscard is not null && (step.ToolCalls.Count > 0 && !awaitingConfirmation
                    || step.ToolCalls.Count == 0 && !awaitingConfirmation && cards.Count == 0 && actions.Count == 0 && !challenged && ClaimsDone(step.Reply)))
                    await onDiscard();
                promptTokens += step.PromptTokens; reusedTokens += step.ReusedTokens; completionTokens += step.CompletionTokens;
                memory.AddRange(step.Memory);
                // The model must not announce a finished action it never ran. Ask once more, then refuse the claim.
                if (step.ToolCalls.Count == 0 && !awaitingConfirmation && cards.Count == 0 && actions.Count == 0 && ClaimsDone(step.Reply))
                {
                    if (!challenged)
                    {
                        challenged = true;
                        AssistantMetrics.Add("claims.blocked");
                        messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = step.Reply });
                        messages.Add(new JsonObject { ["role"] = "user", ["content"] = "Check: no tool was called, so nothing has been done. Call the right tool now, or tell me plainly that you cannot do it. Answer in the same language as my request." });
                        continue;
                    }
                    step = new BrainStep(arabic ? "ما قدرت أنفّذ هاد الطلب. جرّب تعيد صياغته أو استخدم الصفحة مباشرة." : "I couldn't do that. Try rephrasing it, or use the page directly.", step.ToolCalls);
                }
                if (step.ToolCalls.Count == 0 || awaitingConfirmation)
                {
                    reply = step.Reply;
                    break;
                }
                messages.Add(new JsonObject
                {
                    ["role"] = "assistant", ["content"] = step.Reply,
                    ["tool_calls"] = new JsonArray(step.ToolCalls.Select(c => (JsonNode)new JsonObject { ["name"] = c.Name, ["arguments"] = c.Arguments.DeepClone() }).ToArray())
                });
                foreach (var call in step.ToolCalls)
                {
                    // "Show the services" right after talking about one branch means that branch's services only.
                    if (call.Name == "list_services" && string.IsNullOrWhiteSpace((string?)call.Arguments["branch"])
                        && string.IsNullOrWhiteSpace((string?)call.Arguments["query"]) && FocusBranch(memory) is { } focus)
                        call.Arguments["branch"] = focus;
                    var toolStarted = Stopwatch.GetTimestamp();
                    var outcome = await Measure(call.Name, () => tools.RunAsync(user, call.Name, call.Arguments, ct));
                    toolMs += Stopwatch.GetElapsedTime(toolStarted).TotalMilliseconds;
                    used.Add(offered.Any(t => t.Name == call.Name) ? call.Name : "not-offered");
                    await Audit(user, "tool", call.Name, outcome.Result["ok"]?.GetValue<bool>() == true ? "ok" : (string?)outcome.Result["error"] ?? "failed");
                    cards.AddRange(outcome.Cards);
                    AssistantMetrics.Add(outcome.Result["ok"]?.GetValue<bool>() == true ? "tools.ok" : "tools.refused_or_failed");
                    AssistantMetrics.Add("confirm.offered", outcome.Cards.Count(c => (string?)c["type"] == "confirm"));
                    // Changing the display must not forget what the conversation was about.
                    choiceToken = tools.SaveChoice(user, call.Name, outcome.Cards, call.Arguments, outcome.Result)
                        ?? (round > 0 || DisplayOnly.Contains(call.Name) ? choiceToken : null);
                    actions.AddRange(outcome.Actions);
                    memory.AddRange(outcome.Memory);
                    // A booking card was produced: the spoken booking in progress has done its job.
                    if (call.Name == "create_booking") memory.Add("pending booking none");
                    var shown = outcome.Memory.Select(m => BranchLine().Match(m)).Where(m => m.Success).ToList();
                    if (shown.Count == 1) memory.Add($"focus branch \"{shown[0].Groups[1].Value}\" id={shown[0].Groups[2].Value}");
                    // A few branches were shown together ("the academies in Irbid"): "their services" means these and no others.
                    else if (shown.Count > 1 && shown.Count <= 6)
                        memory.Add("focus branches " + string.Join(',', shown.Select(m => m.Groups[2].Value)));
                    // A lookup for a branch that found none, or a long list: no branch is in focus any more. Checking times or preparing a booking
                    // at a branch does not change which branch the conversation is about.
                    else if (shown.Count > 1 || call.Name == "search_places" || !string.IsNullOrWhiteSpace((string?)call.Arguments["branch"]) && call.Name is not ("check_availability" or "create_booking"))
                        memory.Add("focus none");
                    awaitingConfirmation |= outcome.Cards.Any(c => (string?)c["type"] == "confirm");
                    messages.Add(new JsonObject { ["role"] = "tool", ["name"] = call.Name, ["content"] = DescribeResult(outcome.Result) });
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            Trace("abandoned");
            return Abandoned();
        }
        catch (ResourceFailure e) when (e.Status == 429)
        {
            // The model's line is full: a plain, retryable answer, never a server error.
            Trace("busy");
            Response.Headers["Retry-After"] = "3";
            return Problem(429, e.Code, arabic ? "المساعد مشغول لحظات. جرّب مرة ثانية." : e.Message);
        }
        catch (ResourceFailure e) when (e.Status == 503)
        {
            // Model service is down: answer with the built-in help (no account actions) and say so.
            var fallback = SiteChatController.ReplyTo(text, arabic, user.Role == "User");
            if (fallback.Link is not null)
                cards.Add(AssistantTools.Result(true, fallback.Label ?? fallback.Link, null, fallback.Link));
            Trace(e.Code.ToLowerInvariant());
            return Ok(new { reply = fallback.Message, cards, actions, memory = input.Memory, choice = input.Choice, mode = "limited" });
        }

        if (string.IsNullOrWhiteSpace(reply))
            reply = awaitingConfirmation ? (arabic ? "راجع التفاصيل واضغط تأكيد إذا كل إشي مزبوط." : "Check the details and press Confirm if everything is right.")
                : cards.Count > 0 ? (arabic ? "هاي النتائج." : "Here is what I found.")
                : actions.Count > 0 ? (arabic ? "تمام." : "Done.")
                : (arabic ? "ما قدرت أفهم الطلب. جرّب تحكيه بطريقة ثانية." : "I couldn't work that out. Try saying it another way.");
        reply = PlainText(reply, cards.Count > 0);
        Trace("ok");
        return Ok(new
        {
            reply,
            // A confirmation card must never be cut off by the card limit.
            cards = cards.OrderBy(c => (string?)c["type"] == "confirm" ? 0 : 1).Take(6),
            actions = actions.Take(4),
            memory = string.Join("\n", memory.TakeLast(10).Select(m => m.Length > 400 ? m[..400] : m)),
            awaitingConfirmation,
            choice = choiceToken,
            mode = "ai",
            // Development only: where this turn's time went (numbers, never text), for the per-turn waterfall in the browser.
            timing = HttpContext.RequestServices.GetService<IWebHostEnvironment>()?.IsDevelopment() == true
                ? new { planMs = Math.Round(planMs), toolMs = Math.Round(toolMs), totalMs = Math.Round(Stopwatch.GetElapsedTime(started).TotalMilliseconds),
                    promptTokens, reusedTokens, completionTokens, paths }
                : null
        });
    }

    [HttpPost("/api/assistant/confirm"), Authorize(Roles = "User,Organization,Admin"), EnableRateLimiting("assistant"), RequestSizeLimit(16_000)]
    public async Task<IActionResult> Confirm(ConfirmInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Token) || input.Token.Length > 8000)
            return Problem(400, "VALIDATION_ERROR", "A confirmation token is required.");
        var user = CurrentUser(input.Language == "ar" ? "ar" : "en", null);
        try
        {
            var (ok, message, cards) = await Measure("confirm", () => tools.ConfirmAsync(user, input.Token, ct));
            AssistantMetrics.Add(ok ? "confirm.ok" : "confirm.failed");
            await Audit(user, "confirm", "action", ok ? "ok" : "failed");
            return Ok(new { ok, reply = message, cards, choice = tools.SaveChoice(user, "check_availability", cards) });
        }
        catch (ResourceFailure e)
        {
            var arabic = user.Arabic;
            AssistantMetrics.Add(e.Code switch
            {
                "CONFIRMATION_USED" => "confirm.duplicate_blocked",
                "CONFIRMATION_INVALID" => "confirm.forged_or_foreign_blocked",
                "CONFIRMATION_EXPIRED" => "confirm.expired",
                "CONFIRMATION_SUPERSEDED" => "confirm.superseded",
                _ => "confirm.failed"
            });
            await Audit(user, "confirm", "action", e.Code.ToLowerInvariant());
            var message = e.Code switch
            {
                "APPOINTMENT_PASSED" => arabic ? "الموعد مضى بتوقيت الأردن. ما تم الحجز أو التعديل. اختار موعد مستقبلي." : "That appointment has passed in Jordan. No booking or change was made. Choose a future appointment.",
                "CONFIRMATION_EXPIRED" => arabic ? "انتهت صلاحية التأكيد. اطلب العملية مرة ثانية." : "This confirmation expired. Ask again.",
                "CONFIRMATION_SUPERSEDED" => arabic ? "هالبطاقة انستبدلت بطلب أحدث. استخدم البطاقة الأخيرة." : "A newer request replaced this card. Use the latest one.",
                "CONFIRMATION_USED" => arabic ? "هالتأكيد استُخدم قبل. افتح السجل لتشوف حالته." : "This confirmation was already used. Open the record for its current status.",
                "STALE_BOOKING" or "CONFLICT" => arabic ? "الحجز تغيّر من وقت ما عرضته. اطلب العملية مرة ثانية." : "The booking changed since it was shown. Ask again.",
                _ => arabic ? $"ما تمت العملية: {e.Message}" : $"Not done: {e.Message}"
            };
            return Ok(new { ok = false, reply = message, code = e.Code, cards = new[] { AssistantTools.Result(false, arabic ? "ما تمت العملية" : "Not completed", e.Message) } });
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            var arabic = user.Arabic;
            return Ok(new { ok = false, reply = arabic ? "الحجز تغيّر من وقت ما عرضته. اطلب العملية مرة ثانية." : "The booking changed since it was shown. Ask again.", code = "STALE_BOOKING",
                cards = new[] { AssistantTools.Result(false, arabic ? "ما تمت العملية" : "Not completed") } });
        }
    }

    [AllowAnonymous, HttpPost("/api/assistant/transcribe"), EnableRateLimiting("assistant-voice"), RequestSizeLimit(2_000_000)]
    public Task<IActionResult> Transcribe([FromQuery] string? lang, [FromQuery] string? sid, [FromQuery] string? op, CancellationToken ct) =>
        TranscribeCore(lang, ValidRecordingId(sid) && op == "finish" ? sid : null, ValidRecordingId(sid) && op == "finish" ? "finish" : null, ct);

    private static bool ValidRecordingId(string? id) => id is { Length: >= 8 and <= 64 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    /// <summary>One piece of a recording that is still being made. The text kept so far comes back; the final text comes from /transcribe with op=finish.</summary>
    [AllowAnonymous, HttpPost("/api/assistant/transcribe/piece"), EnableRateLimiting("assistant-voice-pieces"), RequestSizeLimit(2_000_000)]
    public Task<IActionResult> TranscribePiece([FromQuery] string? lang, [FromQuery] string? sid, CancellationToken ct) =>
        ValidRecordingId(sid)
            ? TranscribeCore(lang, sid, "feed", ct)
            : Task.FromResult<IActionResult>(Problem(400, "VALIDATION_ERROR", "A recording id is required."));

    private async Task<IActionResult> TranscribeCore(string? lang, string? sid, string? op, CancellationToken ct)
    {
        var type = Request.ContentType?.Split(';')[0].Trim().ToLowerInvariant();
        if (type is not ("audio/webm" or "audio/ogg" or "audio/mp4" or "audio/wav"))
            return Problem(415, "UNSUPPORTED_AUDIO", "Unsupported recording format.");
        try
        {
            var text = await Measure(op == "feed" ? "transcribe_piece" : "transcribe", () => brain.TranscribeAsync(Request.Body, type, lang ?? "auto", ct, sid, op));
            return Ok(new { text });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return Abandoned(); }
        catch (OperationCanceledException) { Response.Headers["Retry-After"] = "2"; return Problem(504, "SPEECH_TIMEOUT", "Speech recognition is busy. Try again in a moment."); }
        catch (ResourceFailure e) when (e.Code is "SPEECH_BUSY" or "SPEECH_TIMEOUT")
        {
            Response.Headers["Retry-After"] = "2";
            return Problem(e.Status, e.Code, e.Message);
        }
        catch (ResourceFailure e) { return Problem(e.Status, e.Code, e.Message); }
    }

    [AllowAnonymous, HttpPost("/api/assistant/speak"), EnableRateLimiting("assistant-voice"), RequestSizeLimit(8_000)]
    public async Task<IActionResult> Speak(SpeakInput input, [FromServices] IHttpClientFactory clients, CancellationToken ct)
    {
        var text = input.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 1000) return Problem(400, "VALIDATION_ERROR", "Nothing to say.");
        try
        {
            // The site has one voice: this legacy route reads through the same local voice service as /api/voice/speak.
            var audio = await Measure("speak", async () =>
            {
                using var response = await clients.CreateClient(Wusool.Web.Configuration.OmniVoiceProxyHosting.ClientName)
                    .PostAsJsonAsync("speak", new { text }, ct);
                if (!response.IsSuccessStatusCode)
                    throw new ResourceFailure(503, "VOICE_UNAVAILABLE", "The assistant voice is not available right now.");
                return await response.Content.ReadAsByteArrayAsync(ct);
            });
            return File(audio, "audio/wav");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return Abandoned(); }
        catch (HttpRequestException) { return Problem(503, "VOICE_UNAVAILABLE", "The assistant voice is not available right now."); }
        catch (ResourceFailure e) { return Problem(e.Status, e.Code, e.Message); }
    }

    /// <summary>The browser gave up on the request (a newer one, another page): not an error, and there is nobody to answer.</summary>
    private StatusCodeResult Abandoned() => StatusCode(499);

    // In-process bounded latency sample. No account ids, prompts, tool arguments or results are retained.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentQueue<(double Ms, bool Success)>> Latency = new();
    private static readonly string[] MeasuredStages = ["turn", "plan", "confirm", "transcribe", "transcribe_piece", "speak", "voice_proxy", "tool"];
    private static readonly HashSet<string> DisplayOnly = ["set_theme", "set_text_size", "set_language", "set_accessibility", "undo_last_change", "read_page", "highlight_element"];
    internal static void RecordLatency(string stage, double ms, bool success)
    {
        if (!MeasuredStages.Contains(stage)) stage = "tool";
        var q = Latency.GetOrAdd(stage, _ => new());
        q.Enqueue((ms, success));
        while (q.Count > 256) q.TryDequeue(out _);
    }

    [HttpGet("/api/assistant/metrics"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Metrics(CancellationToken ct)
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id is null || !await HttpContext.RequestServices.GetRequiredService<AdminSecurity>().Granted(id, "admin.read", ct)) return Forbid();
        var stages = Latency.OrderBy(x => x.Key).Select(x => {
            var rows = x.Value.ToArray();
            var ms = rows.Where(r => r.Success).Select(r => r.Ms).OrderBy(v => v).ToArray();
            double? Percentile(double p) => ms.Length == 0 ? null : Math.Round(ms[Math.Max(0, (int)Math.Ceiling(ms.Length * p) - 1)], 2);
            return new { stage = x.Key, samples = rows.Length, completed = ms.Length, exceptionsOrHttpFailures = rows.Length - ms.Length, p50Ms = Percentile(.5), p95Ms = Percentile(.95), p99Ms = Percentile(.99) };
        }).ToArray();
        var health = await brain.HealthAsync(ct);
        var now = clock.GetUtcNow();
        return Ok(new
        {
            scope = "this web process; last 256 samples per stage; successful timings only; not semantic accuracy",
            stages,
            since = AssistantMetrics.Since,
            counters = AssistantMetrics.Snapshot(),
            activeUsers = AssistantMetrics.Active(now),
            activeWindowMinutes = (int)AssistantMetrics.ActiveWindow.TotalMinutes,
            service = new { health.Brain, health.Stt, health.Tts, circuit = PythonAssistantBrain.Shared.State },
            evaluation = OfflineEvaluation()
        });
    }

    /// <summary>The last recorded offline test run (tools/wusool-assistant/eval/summary.json), or null when there is none.</summary>
    private JsonNode? OfflineEvaluation()
    {
        var root = HttpContext?.RequestServices.GetService<IWebHostEnvironment>()?.ContentRootPath;
        if (root is null) return null;
        var path = Path.Combine(root, "..", "..", "tools", "wusool-assistant", "eval", "summary.json");
        try
        {
            var file = new FileInfo(path);
            return file is { Exists: true, Length: < 64_000 } ? JsonNode.Parse(System.IO.File.ReadAllText(path)) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private async Task<T> Measure<T>(string stage, Func<Task<T>> run)
    {
        var start = Stopwatch.GetTimestamp();
        var success = false;
        try { var result = await run(); success = true; return result; }
        finally {
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            RecordLatency(stage, elapsed, success);
            logger.LogInformation("Assistant stage {Stage} took {ElapsedMs:F2} ms", stage, elapsed);
        }
    }

    /// <summary>Page text is untrusted: control characters are dropped and the length is capped before it reaches the model.</summary>
    private static readonly System.Text.RegularExpressions.Regex DoneClaim = new(
        @"\b(has|have) been (filled|highlighted|opened|changed|set|turned|switched|cancel+ed|booked|created|sent|updated|saved|enabled|disabled)\b|\bI('ve| have) (filled|highlighted|opened|changed|set|turned|switched|booked|cancel+ed|created|sent|updated|saved)\b|\bis now (highlighted|filled|on|off|enabled|disabled)\b|تم(ت)? (تعبئة|تسليط|فتح|تغيير|تفعيل|إلغاء|حجز|إنشاء|إرسال|تبديل|تعديل|حفظ|ضبط)|((شيلت|شلت|حذفت)(ه|ها|لك)|شيلتك|لغيتلك|كنسلت(ه|لك)|عبّيت|عبيت|فتحت|غيّرت|غيرت|حجزت|ألغيت|الغيت|أرسلت|ارسلت|فعّلت|فعلت)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    public static bool ClaimsDone(string? reply) => !string.IsNullOrWhiteSpace(reply) && DoneClaim.IsMatch(reply);

    public static string CleanContext(string? text)
    {
        var clean = new string((text ?? "").Where(c => !char.IsControl(c) || c == (char)10).ToArray()).Trim();
        return clean.Length > 1200 ? clean[..1200] : clean;
    }

    // A tool that showed exactly one branch writes `branch "<name>" id=<guid> ...` to memory; that branch is then in focus.
    [GeneratedRegex("^branch \"([^\"\n]*)\" id=([0-9a-fA-F-]{36})")]
    private static partial Regex BranchLine();

    [GeneratedRegex("^focus (?:branch \"[^\"\n]*\" id=([0-9a-fA-F-]{36})|branches ([0-9a-fA-F-]{36}(?:,[0-9a-fA-F-]{36})+)|none)$")]
    private static partial Regex FocusLine();

    /// <summary>The id of the branch the conversation is about, from the newest focus line, or null.</summary>
    private static string? FocusBranch(IEnumerable<string> memory)
    {
        var last = memory.Select(m => FocusLine().Match(m)).LastOrDefault(m => m.Success);
        return last is not { Success: true } ? null : last.Groups[1].Success ? last.Groups[1].Value : last.Groups[2].Success ? last.Groups[2].Value : null;
    }

    private static string PagePath(string? page)
    {
        if (string.IsNullOrWhiteSpace(page) || !Uri.TryCreate(page, UriKind.RelativeOrAbsolute, out var uri)) return "";
        var path = uri.IsAbsoluteUri ? uri.AbsolutePath : page.Split('?', '#')[0];
        return path.Length > 120 ? path[..120] : path;
    }

    private ObjectResult Problem(int status, string code, string detail)
    {
        var problem = new ProblemDetails { Status = status, Title = "Assistant request could not be completed.", Detail = detail };
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }

    /// <summary>Replies may be spoken aloud, so the model's markdown (bold, headings, bullets, numbering) is flattened to plain sentences.</summary>
    internal static string PlainText(string text, bool hasCards = false)
    {
        var lines = (text ?? "").Split((char)10)
            .Select(l => System.Text.RegularExpressions.Regex.Replace(l.Trim(), @"^(#{1,6}\s+|[-*•]\s+|\d{1,2}[.)]\s+)", ""))
            .Where(l => l.Length > 0);
        var joined = string.Join(" ", lines).Replace("**", "").Replace("__", "").Replace("`", "");
        joined = System.Text.RegularExpressions.Regex.Replace(joined, @"WUS-[0-9A-Fa-f]{8,}", "");
        joined = System.Text.RegularExpressions.Regex.Replace(joined, @"\s{2,}", " ").Trim();
        // The cards already list every item, so a long spoken reply is cut to its opening sentence(s).
        if (hasCards && joined.Length > 260)
        {
            var cut = joined.IndexOfAny(['.', '؟', '?', ':', '!'], 40);
            if (cut > 0 && cut < 260) joined = joined[..(cut + 1)].TrimEnd(':').Trim();
        }
        return joined;
    }

    /// <summary>Records only the tool name and outcome (never prompts, arguments or results) in the existing security event log.</summary>
    private async Task Audit(AssistantUser user, string kind, string name, string outcome)
    {
        if (user.Id is null) return;
        var label = $"assistant.{kind}.{name}.{outcome}";
        await audit.Record(label.Length > 100 ? label[..100] : label, user.Id, HttpContext.TraceIdentifier, CancellationToken.None);
    }

    /// <summary>The caller's own recent assistant operations, newest first.</summary>
    [HttpGet("/api/assistant/history"), Authorize(Roles = "User,Organization,Admin")]
    public async Task<IActionResult> History(CancellationToken ct)
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var rows = await db.Set<SecurityEvent>().AsNoTracking()
            .Where(e => e.UserId == id && e.Event.StartsWith("assistant."))
            .OrderByDescending(e => e.OccurredAt).Take(30)
            .Select(e => new { e.Event, e.OccurredAt }).ToListAsync(ct);
        return Ok(new
        {
            items = rows.Select(r =>
            {
                var parts = r.Event.Split('.', 4);
                return new { at = r.OccurredAt, kind = parts.ElementAtOrDefault(1), tool = parts.ElementAtOrDefault(2), outcome = parts.ElementAtOrDefault(3) };
            })
        });
    }

    // ------------------------------------------------------------------ conversation continuity
    // The site forbids browser-side persistence, so the open conversation is kept in server memory for 30 idle minutes,
    // keyed by an HttpOnly cookie plus the signed-in account. It never reaches the database.
    private const string ConversationCookie = "__Host-Wusool.Assistant";

    public sealed record ConversationState(string? Json);

    // Anyone may save a conversation, so it has its own cache with a ceiling (40 million characters) instead of the shared one.
    private static readonly Microsoft.Extensions.Caching.Memory.MemoryCache Conversations =
        new(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions { SizeLimit = 40_000_000 });

    private string ConversationKey(bool create)
    {
        var id = Request.Cookies[ConversationCookie];
        if (string.IsNullOrEmpty(id) || id.Length != 32)
        {
            if (!create) return "";
            id = Guid.NewGuid().ToString("N");
            Response.Cookies.Append(ConversationCookie, id, new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/", IsEssential = true });
        }
        return $"assistant-conversation:{id}:{User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "visitor"}";
    }

    [AllowAnonymous, HttpGet("/api/assistant/conversation")]
    public IActionResult GetConversation()
    {
        var key = ConversationKey(false);
        return Ok(new { state = key.Length > 0 && Conversations.TryGetValue(key, out object? json) ? json as string : null });
    }

    [AllowAnonymous, HttpPut("/api/assistant/conversation"), EnableRateLimiting("assistant-conversation"), RequestSizeLimit(90_000)]
    public IActionResult PutConversation(ConversationState input)
    {
        if (string.IsNullOrEmpty(input.Json) || input.Json.Length > 80_000) return Problem(400, "VALIDATION_ERROR", "Conversation state is too large.");
        System.Text.Json.Nodes.JsonNode? parsed;
        try { parsed = JsonNode.Parse(input.Json); } catch (System.Text.Json.JsonException) { parsed = null; }
        if (parsed is not JsonObject) return Problem(400, "VALIDATION_ERROR", "Conversation state must be a JSON object.");
        Microsoft.Extensions.Caching.Memory.CacheExtensions.Set(Conversations, ConversationKey(true), input.Json, new Microsoft.Extensions.Caching.Memory.MemoryCacheEntryOptions { SlidingExpiration = TimeSpan.FromMinutes(30), Size = input.Json.Length });
        return NoContent();
    }

    [AllowAnonymous, HttpDelete("/api/assistant/conversation")]
    public IActionResult DeleteConversation()
    {
        var key = ConversationKey(false);
        if (key.Length > 0) Conversations.Remove(key);
        return NoContent();
    }
}
