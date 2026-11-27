using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
namespace Wusool.Web.AI.Localization;
// Derived immutable release cache, never a business store or fallback. SQL publication/revocation is checked by the caller on every request.
public static class PublishedVisualIndex
{
 static readonly MemoryCache Cache=new(new MemoryCacheOptions{SizeLimit=32*1024*1024});
 public static LocalizationRelease? Read(Guid id,Guid version,string json)
 {
  var key=(id,version);if(Cache.TryGetValue<LocalizationRelease>(key,out var cached))return cached;
  var release=JsonSerializer.Deserialize<LocalizationRelease>(json,new JsonSerializerOptions(JsonSerializerDefaults.Web));if(release==null)return null;
  var size=(long)json.Length*2+release.Captures.Sum(c=>(long)c.Vector.Length*4+1024);if(size<=32*1024*1024)Cache.Set(key,release,new MemoryCacheEntryOptions{Size=size,SlidingExpiration=TimeSpan.FromMinutes(5)});
  return release;
 }
}
