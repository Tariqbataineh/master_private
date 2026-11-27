using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
namespace Wusool.Web.AI.Localization;
public sealed record LocalizationProof(string Owner,Guid Branch,Guid Map,Guid Node,string Source,DateTimeOffset Expires,Guid? Release=null,string? ImageHash=null);
public sealed class LocalizationProofs(IDataProtectionProvider provider,TimeProvider? time=null)
{
 readonly IDataProtector protector=provider.CreateProtector("Wusool.Localization.StartProof.v1");
 public string Issue(ClaimsPrincipal principal,Guid branch,Guid map,Guid node,string source,Guid? release=null,string? imageHash=null)=>protector.Protect(JsonSerializer.Serialize(new LocalizationProof(principal.FindFirstValue(ClaimTypes.NameIdentifier)??throw new InvalidOperationException("Server identity required"),branch,map,node,source,(time??TimeProvider.System).GetUtcNow().AddMinutes(2),release,imageHash)));
 public LocalizationProof? Validate(string? token,ClaimsPrincipal principal,Guid branch,Guid map,Guid node,params string[] sources){if(token==null||token.Length>8192)return null;try{var proof=JsonSerializer.Deserialize<LocalizationProof>(protector.Unprotect(token));return proof!=null&&proof.Owner==principal.FindFirstValue(ClaimTypes.NameIdentifier)&&proof.Branch==branch&&proof.Map==map&&proof.Node==node&&proof.Expires>(time??TimeProvider.System).GetUtcNow()&&sources.Contains(proof.Source)?proof:null;}catch(Exception e)when(e is System.Security.Cryptography.CryptographicException or JsonException){return null;}}
}
