using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;

namespace Wusool.Web.Configuration;

// Visitor guide inside Orange Coding Academy Irbid: page, its static files, and the photo -> place lookup.
// Directions themselves are looked up in guide.json on the client; the only server work is forwarding a photo to the
// local recognizer service. When that service is not configured or not running, the page falls back to picking the place
// by hand, so the guide never depends on it.
public static class OrangeAcademyGuideHosting
{
    public const string RecognizerClient = "Wusool.OrangeAcademyRecognizer";
    public const string RateLimitPolicy = "orange-guide-locate";
    public const int MaxPhotoBytes = 6 * 1024 * 1024;
    public const int MaxManyPhotos = 3;
    public const int MaxManyPhotoBytes = 2 * 1024 * 1024;   // the page shrinks photos to ~300 KB before sending
    public const int MaxManyBodyBytes = 9 * 1024 * 1024;     // 3 photos as base64 plus JSON framing

    // No inline script or eval; styles may be inline because the shared preferences bar injects a <style>.
    public const string ContentSecurityPolicy =
        "default-src 'none'; base-uri 'none'; object-src 'none'; frame-ancestors 'none'; form-action 'none'; " +
        "script-src 'self'; style-src 'self' 'unsafe-inline'; " +
        "font-src 'self' data:; img-src 'self' data: blob:; connect-src 'self'; media-src blob:";

    public static void MapOrangeAcademyGuide(this WebApplication app)
    {
        var root = Path.Combine(app.Environment.WebRootPath, "orange-guide");
        var guidePath = Path.Combine(root, "guide.json");
        if (!File.Exists(guidePath)) return;

        var placeIds = JsonDocument.Parse(File.ReadAllText(guidePath)).RootElement.GetProperty("places")
            .EnumerateArray().Select(p => p.GetProperty("id").GetString()!).ToHashSet(StringComparer.Ordinal);

        app.MapGet("/visitor/html/academy-guide.html", (HttpContext http) =>
        {
            http.Response.Headers.ContentSecurityPolicy = ContentSecurityPolicy;
            http.Response.Headers.CacheControl = "no-store";
            http.Response.Headers["Referrer-Policy"] = "no-referrer";
            return Results.File(Path.Combine(root, "index.html"), "text/html; charset=utf-8");
        }).AllowAnonymous();

        var types = new Dictionary<string, string>
        { [".js"] = "text/javascript", [".css"] = "text/css", [".json"] = "application/json", [".jpg"] = "image/jpeg" };
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (relative == "index.html" || !types.TryGetValue(Path.GetExtension(file), out var type)) continue;
            var cache = relative.StartsWith("thumbs/", StringComparison.Ordinal) ? "public, max-age=86400" : "no-cache";
            app.MapGet("/orange-guide/" + relative, (HttpContext http) =>
            {
                http.Response.Headers.CacheControl = cache;
                return Results.File(file, type);
            }).AllowAnonymous();
        }

        app.MapPost("/orange-guide/api/locate", (HttpContext http, IHttpClientFactory clients, IConfiguration config, CancellationToken ct)
            => Locate(http, clients, config, placeIds, ct))
            .AllowAnonymous().DisableAntiforgery().RequireRateLimiting(RateLimitPolicy);

        app.MapPost("/orange-guide/api/locate-many", (HttpContext http, IHttpClientFactory clients, IConfiguration config, CancellationToken ct)
            => LocateMany(http, clients, config, placeIds, ct))
            .AllowAnonymous().DisableAntiforgery().RequireRateLimiting(RateLimitPolicy);
    }

    private static async Task<IResult> Locate(HttpContext http, IHttpClientFactory clients, IConfiguration config,
        HashSet<string> placeIds, CancellationToken ct)
    {
        var contentType = http.Request.ContentType?.Split(';')[0].Trim().ToLowerInvariant();
        if (contentType is not ("image/jpeg" or "image/png" or "image/webp"))
            return Results.Json(new { error = "unsupported_media_type" }, statusCode: StatusCodes.Status415UnsupportedMediaType);
        if (http.Request.ContentLength is null or <= 0 or > MaxPhotoBytes)
            return Results.Json(new { error = "photo_size" }, statusCode: StatusCodes.Status413PayloadTooLarge);
        // Kestrel enforces this itself; hosts without the feature (test server) rely on ReadLimited below.
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = MaxPhotoBytes;

        var photo = await ReadLimited(http.Request.Body, MaxPhotoBytes, ct);
        if (photo is null) return Results.Json(new { error = "photo_size" }, statusCode: StatusCodes.Status413PayloadTooLarge);
        if (!LooksLike(photo, contentType)) return Results.Json(new { error = "not_an_image" }, statusCode: StatusCodes.Status400BadRequest);

        using var body = new ByteArrayContent(photo);
        body.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return await Forward(clients, config, placeIds, "/api/locate", body, ct);
    }

    // 1 to 3 photos of the same spot as base64 in JSON; every photo is checked before anything leaves this server.
    private static async Task<IResult> LocateMany(HttpContext http, IHttpClientFactory clients, IConfiguration config,
        HashSet<string> placeIds, CancellationToken ct)
    {
        var contentType = http.Request.ContentType?.Split(';')[0].Trim().ToLowerInvariant();
        if (contentType != "application/json")
            return Results.Json(new { error = "unsupported_media_type" }, statusCode: StatusCodes.Status415UnsupportedMediaType);
        if (http.Request.ContentLength is null or <= 0 or > MaxManyBodyBytes)
            return Results.Json(new { error = "photo_size" }, statusCode: StatusCodes.Status413PayloadTooLarge);
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = MaxManyBodyBytes;

        var raw = await ReadLimited(http.Request.Body, MaxManyBodyBytes, ct);
        if (raw is null) return Results.Json(new { error = "photo_size" }, statusCode: StatusCodes.Status413PayloadTooLarge);

        var encoded = new List<string>();
        try
        {
            using var request = JsonDocument.Parse(raw);
            if (request.RootElement.ValueKind != JsonValueKind.Object || !request.RootElement.TryGetProperty("photos", out var photos)
                || photos.ValueKind != JsonValueKind.Array)
                return Results.Json(new { error = "bad_request" }, statusCode: StatusCodes.Status400BadRequest);
            var count = photos.GetArrayLength();
            if (count is < 1 or > MaxManyPhotos) return Results.Json(new { error = "photo_count" }, statusCode: StatusCodes.Status400BadRequest);
            foreach (var item in photos.EnumerateArray())
            {
                var text = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
                if (string.IsNullOrEmpty(text)) return Results.Json(new { error = "bad_request" }, statusCode: StatusCodes.Status400BadRequest);
                byte[] bytes;
                try { bytes = Convert.FromBase64String(text); }
                catch (FormatException) { return Results.Json(new { error = "bad_request" }, statusCode: StatusCodes.Status400BadRequest); }
                if (bytes.Length > MaxManyPhotoBytes) return Results.Json(new { error = "photo_size" }, statusCode: StatusCodes.Status413PayloadTooLarge);
                if (!(LooksLike(bytes, "image/jpeg") || LooksLike(bytes, "image/png") || LooksLike(bytes, "image/webp")))
                    return Results.Json(new { error = "not_an_image" }, statusCode: StatusCodes.Status400BadRequest);
                encoded.Add(text);
            }
        }
        catch (JsonException) { return Results.Json(new { error = "bad_request" }, statusCode: StatusCodes.Status400BadRequest); }

        using var content = new StringContent(JsonSerializer.Serialize(new { photos = encoded }), System.Text.Encoding.UTF8, "application/json");
        return await Forward(clients, config, placeIds, "/api/locate-many", content, ct);
    }

    // Visitor photos are only ever sent to a recognizer on this machine unless an operator explicitly allows otherwise.
    private static async Task<IResult> Forward(IHttpClientFactory clients, IConfiguration config, HashSet<string> placeIds,
        string path, HttpContent content, CancellationToken ct)
    {
        var unavailable = Results.Json(new { available = false });
        var url = config["OrangeAcademyGuide:RecognizerUrl"];
        if (!Uri.TryCreate(url, UriKind.Absolute, out var baseUri) || baseUri.Scheme is not ("http" or "https")) return unavailable;
        if (!baseUri.IsLoopback && !config.GetValue<bool>("OrangeAcademyGuide:AllowRemoteRecognizer")) return unavailable;

        try
        {
            using var response = await clients.CreateClient(RecognizerClient).PostAsync(new Uri(baseUri, path), content, ct);
            if (!response.IsSuccessStatusCode) return unavailable;
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var rootElement = json.RootElement;

            var candidates = new List<string>();
            if (rootElement.TryGetProperty("candidates", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var item in list.EnumerateArray().Take(3))
                    if (item.TryGetProperty("id", out var id) && id.GetString() is { } value && placeIds.Contains(value)) candidates.Add(value);

            string? auto = rootElement.TryGetProperty("auto", out var a) && a.ValueKind == JsonValueKind.String && placeIds.Contains(a.GetString()!) ? a.GetString() : null;
            var confident = auto is not null && rootElement.TryGetProperty("confident", out var c) && c.ValueKind == JsonValueKind.True;
            return Results.Json(new { available = true, confident, auto = confident ? auto : null, candidates });
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            if (ct.IsCancellationRequested) throw;
            return unavailable;
        }
    }

    private static async Task<byte[]?> ReadLimited(Stream stream, int max, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > max) return null;
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    private static bool LooksLike(byte[] b, string type) => type switch
    {
        "image/jpeg" => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF,
        "image/png" => b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47,
        "image/webp" => b.Length > 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P',
        _ => false
    };
}
