using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Wusool.Application.Catalog;
namespace Wusool.Web.AI;

public sealed record OrangeDestination(string Id,string Name,bool? Wheelchair=null);
public sealed record OrangeStatus(bool Ready,bool Voice,[property:JsonPropertyName("vision_ready")]bool VisionReady,string Vision,IReadOnlyList<OrangeDestination> Destinations,IReadOnlyList<string>? Photos=null);
public sealed record OrangeState(string Session,string Status,string Text,string? Place,int? Step,int? Total,
 [property:JsonPropertyName("last_step")]string? LastStep,[property:JsonPropertyName("speech_id")]int SpeechId,
 [property:JsonPropertyName("play_audio")]bool PlayAudio,string? Audio,
 IReadOnlyList<OrangeDestination>? Path=null,int Reached=0);

public interface IOrangeGuide
{
 Task<OrangeStatus> Status(string? language,CancellationToken ct);
 Task<OrangeState> Start(string destination,string mode,string? language,CancellationToken ct);
 Task<OrangeState> Frame(string session,byte[] jpeg,CancellationToken ct);
 Task<byte[]> Audio(string session,int speechId,CancellationToken ct);
 Task<byte[]> Photo(string place,CancellationToken ct);
}

/// <summary>
/// Client of the local Orange Irbid guide service (Python, loopback only).
/// The service recognises landmarks in camera frames and answers with the written route. Frames are not stored.
/// </summary>
public sealed class OrangeGuideClient(HttpClient http,IConfiguration config):IOrangeGuide
{
 static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
 public static bool ValidSession(string? session)=>session is not null&&Regex.IsMatch(session,@"\A[A-Za-z0-9_-]{20,64}\z");

 public static bool ValidPlace(string? place)=>place is not null&&Regex.IsMatch(place,@"\A[a-z_]{2,40}\z");

 Uri Endpoint()
 {
  if(!config.GetValue<bool>("OrangeGuide:Enabled"))throw new ResourceFailure(503,"GUIDE_DISABLED","The local guide is disabled by server configuration.");
  var endpoint=config["OrangeGuide:Endpoint"]??"http://127.0.0.1:8780";
  if(!Uri.TryCreate(endpoint,UriKind.Absolute,out var uri)||!uri.IsLoopback||uri.Scheme!="http"||uri.UserInfo.Length!=0||uri.AbsolutePath!="/"||uri.Query.Length!=0)
   throw new ResourceFailure(503,"GUIDE_CONFIGURATION","Only a local guide endpoint is supported.");
  return uri;
 }

 async Task<byte[]> Send(HttpMethod method,string path,HttpContent? content,string? session,CancellationToken ct)
 {
  using var request=new HttpRequestMessage(method,new Uri(Endpoint(),path)){Content=content};
  if(session is not null)
  {
   if(!ValidSession(session))throw new ResourceFailure(400,"GUIDE_SESSION","Invalid guide session.");
   request.Headers.Add("X-Guide-Session",session);
  }
  try
  {
   using var response=await http.SendAsync(request,ct);
   if(response.StatusCode==HttpStatusCode.NotFound&&session is not null)throw new ResourceFailure(410,"GUIDE_SESSION_EXPIRED","The guidance session ended. Start again.");
   if(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge)throw new ResourceFailure(400,"GUIDE_REJECTED","The guide did not accept this request.");
   if(!response.IsSuccessStatusCode)throw new ResourceFailure(503,"GUIDE_UNAVAILABLE","The local guide could not answer.");
   return await response.Content.ReadAsByteArrayAsync(ct);
  }
  catch(HttpRequestException){throw new ResourceFailure(503,"GUIDE_UNAVAILABLE","Cannot reach the local guide service. Start it with start.bat.");}
  catch(OperationCanceledException)when(!ct.IsCancellationRequested){throw new ResourceFailure(504,"GUIDE_TIMEOUT","The guide took too long. Try again.");}
 }

 static T Read<T>(byte[] body)
 {
  try{return JsonSerializer.Deserialize<T>(body,Json)??throw new JsonException();}
  catch(JsonException){throw new ResourceFailure(502,"GUIDE_INVALID_OUTPUT","The guide answer could not be read.");}
 }

 static string Language(string? language)=>language=="en"?"en":"ar";
 public async Task<OrangeStatus> Status(string? language,CancellationToken ct)=>Read<OrangeStatus>(await Send(HttpMethod.Get,"/api/status?lang="+Language(language),null,null,ct));
 public async Task<OrangeState> Start(string destination,string mode,string? language,CancellationToken ct)=>
  Read<OrangeState>(await Send(HttpMethod.Post,"/api/live/start",new StringContent(JsonSerializer.Serialize(new{destination,mode,landmark_only=true,language=Language(language)}),System.Text.Encoding.UTF8,"application/json"),null,ct));
 public async Task<OrangeState> Frame(string session,byte[] jpeg,CancellationToken ct)
 {
  var content=new ByteArrayContent(jpeg);content.Headers.ContentType=new MediaTypeHeaderValue("image/jpeg");
  return Read<OrangeState>(await Send(HttpMethod.Post,"/api/live/frame",content,session,ct));
 }
 public Task<byte[]> Photo(string place,CancellationToken ct)
 {
  if(!ValidPlace(place))throw new ResourceFailure(400,"GUIDE_PLACE","Invalid place.");
  return Send(HttpMethod.Get,$"/photo-place/{place}.jpg",null,null,ct);
 }
 public Task<byte[]> Audio(string session,int speechId,CancellationToken ct)
 {
  if(!ValidSession(session))throw new ResourceFailure(400,"GUIDE_SESSION","Invalid guide session.");
  return Send(HttpMethod.Get,$"/api/live/audio/{session}/{speechId}",null,null,ct);
 }
}
