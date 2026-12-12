using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Wusool.Application.Catalog;
namespace Wusool.Web.AI;
public sealed record VisionObservation(string Kind,string Description);
public sealed record VisionResult(IReadOnlyList<VisionObservation> Observations,string VisibleText,string Limitations);
public interface IWusoolVision {Task<VisionResult> Analyze(IReadOnlyList<byte[]> frames,CancellationToken ct,string? reviewedContext=null);}
// The model observes pixels only. No model-generated locations, scores or walking directions are accepted.
public sealed class PythonVision(HttpClient http,IConfiguration config):IWusoolVision
{
 private static readonly SemaphoreSlim Capacity=new(1,1);
 public const string Model="orange-ramp-r2";
 public static readonly HashSet<string> Kinds=["door","corridor","sign","elevator","stairs","ramp","obstacle","handrail","unknown"];
 static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,RespectNullableAnnotations=true,RespectRequiredConstructorParameters=true};
 public static VisionResult Validate(string json){VisionResult? result;try{result=JsonSerializer.Deserialize<VisionResult>(json,Json);}catch(JsonException){throw new ResourceFailure(502,"AI_INVALID_OUTPUT","The local model returned an invalid observation contract.");}if(result==null||result.Observations.Count>30||result.Observations.Any(x=>!Kinds.Contains(x.Kind)||string.IsNullOrWhiteSpace(x.Description)||x.Description.Length>800)||result.VisibleText.Length>2000||result.Limitations.Length>2000)throw new ResourceFailure(502,"AI_INVALID_OUTPUT","The local model response exceeded its observation contract.");
 // Small local models can loop and repeat one observation until the item limit; keep each distinct observation once.
 var distinct=result.Observations.GroupBy(x=>(x.Kind,System.Text.RegularExpressions.Regex.Replace(x.Description.Trim().ToLowerInvariant(),@"\s+"," "))).Select(g=>g.First()).ToList();
 return distinct.Count==result.Observations.Count?result:result with{Observations=distinct};}

 public static Uri LocalEndpoint(string? value, int port)
 {
     if (!Uri.TryCreate(value ?? $"http://127.0.0.1:{port}", UriKind.Absolute, out var endpoint)
         || !endpoint.IsLoopback || endpoint.Scheme != "http" || endpoint.UserInfo.Length != 0
         || endpoint.AbsolutePath != "/" || endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0)
         throw new ResourceFailure(503, "LOCAL_AI_CONFIGURATION", "The Python service must run on the local host.");
     return endpoint;
 }

 public async Task<VisionResult> Analyze(IReadOnlyList<byte[]> frames, CancellationToken ct, string? reviewedContext = null)
 {
     if (!config.GetValue<bool>("PythonVision:Enabled"))
         throw new ResourceFailure(503, "PYTHON_VISION_DISABLED", "Local Python photo analysis is disabled.");
     if (frames.Count is < 1 or > 6 || frames.Any(frame => frame.Length is < 1 or > 8 * 1024 * 1024))
         throw new ResourceFailure(400, "FRAME_LIMIT", "Provide one to six frames of up to 8 MB each.");
     var uri = new Uri(LocalEndpoint(config["PythonVision:Endpoint"], 8781), "/api/vision");
     if (!await Capacity.WaitAsync(0, ct))
         throw new ResourceFailure(429, "AI_BUSY", "Photo analysis is busy. Try again in a moment.");
     try
     {
         var payload = JsonSerializer.SerializeToUtf8Bytes(new { frames = frames.Select(Convert.ToBase64String).ToArray() });
         using var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = new ByteArrayContent(payload) };
         request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
         using var response = await http.SendAsync(request, ct);
         if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
             throw new ResourceFailure(429, "AI_BUSY", "Photo analysis is busy. Try again in a moment.");
         if (!response.IsSuccessStatusCode)
             throw new ResourceFailure(503, "PYTHON_VISION_UNAVAILABLE", "The local Python analyzer could not process the photos.");
         return Validate(await response.Content.ReadAsStringAsync(ct));
     }
     catch (HttpRequestException)
     {
         throw new ResourceFailure(503, "PYTHON_VISION_UNAVAILABLE", "Start the local Python analyzer to analyze photos.");
     }
     catch (OperationCanceledException) when (!ct.IsCancellationRequested)
     {
         throw new ResourceFailure(504, "AI_TIMEOUT", "Photo analysis timed out.");
     }
     finally
     {
         Capacity.Release();
     }
 }
}
