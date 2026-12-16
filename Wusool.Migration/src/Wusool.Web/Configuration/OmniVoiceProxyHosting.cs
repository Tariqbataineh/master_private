using System.Net.Http.Json;

namespace Wusool.Web.Configuration;

/// <summary>Same-origin proxy so all Wusool pages use the local OmniVoice voice without browser CORS exceptions.</summary>
public static class OmniVoiceProxyHosting
{
    public const string ClientName = "Wusool.OmniVoice";
    public const string DefaultEndpoint = "http://127.0.0.1:18793/";
    public const string RateLimitPolicy = "site-voice";
    private const int MaxCharacters = 1000;
    private const int MaxAudioBytes = 12 * 1024 * 1024;

    public static void MapOmniVoiceProxy(this WebApplication app)
    {
        app.MapPost("/api/voice/speak", Speak)
            .AllowAnonymous()
            .DisableAntiforgery()
            .RequireRateLimiting(RateLimitPolicy);
    }

    private static async Task<IResult> Speak(VoiceRequest request, IHttpClientFactory clients, HttpContext http, CancellationToken ct)
    {
        var text = request.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxCharacters)
            return Results.BadRequest(new { error = $"text must be 1-{MaxCharacters} characters" });

        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var success = false;
        try
        {
            var language = request.Language is "ar" or "en" ? request.Language : null;
            using var response = await clients.CreateClient(ClientName)
                .PostAsJsonAsync("speak", new { text, language }, ct);
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable)
                {   // the voice service is busy (its queue deadline): say so, and when to ask again, so the page does not guess
                    http.Response.Headers["X-Voice-Failure"] = "busy";
                    http.Response.Headers.RetryAfter = response.Headers.RetryAfter?.Delta is { } delta ? ((int)Math.Ceiling(delta.TotalSeconds)).ToString() : "2";
                    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
                }
                http.Response.Headers["X-Voice-Failure"] = "upstream-error";
                return Results.StatusCode(StatusCodes.Status502BadGateway);
            }

            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (!string.Equals(contentType, "audio/wav", StringComparison.OrdinalIgnoreCase))
                return Results.StatusCode(StatusCodes.Status502BadGateway);
            if (response.Content.Headers.ContentLength is > MaxAudioBytes)
                return Results.StatusCode(StatusCodes.Status502BadGateway);

            var audio = await response.Content.ReadAsByteArrayAsync(ct);
            if (audio.Length is 0 or > MaxAudioBytes)
                return Results.StatusCode(StatusCodes.Status502BadGateway);
            success = true;
            return Results.Bytes(audio, "audio/wav");
        }
        catch (HttpRequestException)
        {
            http.Response.Headers["X-Voice-Failure"] = "unreachable";
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {   // transport timeout (not a client cancel): the abandoned upstream request is cancelled by this disconnect
            http.Response.Headers["X-Voice-Failure"] = "transport-timeout";
            return Results.StatusCode(StatusCodes.Status504GatewayTimeout);
        }
        finally
        {
            Wusool.Web.Controllers.Api.AssistantController.RecordLatency("voice_proxy", System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds, success);
        }
    }

    private sealed record VoiceRequest(string? Text, string? Language);
}
