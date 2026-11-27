using System.Security.Claims;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;
using Wusool.Domain.Profiles;
using Wusool.Infrastructure.Profiles;
namespace Wusool.BalancedPreparation;

// Apply only inside the existing caller's transaction, after loading the aggregate
// with a server-derived owner. No persistence or commit is performed here.
public static class BalancedProfileEdit
{
 public static UserProfile Create(ClaimsPrincipal principal,IReadOnlyDictionary<string,string?> fields)
 {
  var row=new UserProfile{UserId=BalancedCompatibility.Actor(principal,"User")};
  Apply(row,principal,null,fields,true);return row;
 }
 public static void Apply(UserProfile row,ClaimsPrincipal principal,Guid? expected,IReadOnlyDictionary<string,string?> fields,bool creating=false)
 {
  if(row.UserId!=BalancedCompatibility.Actor(principal,"User"))throw new ResourceFailure(404,"PROFILE_NOT_FOUND","Profile unavailable.");
  if(!creating)BalancedCompatibility.Expected(row.Version,expected);
  if(fields.Count==0)throw new ProfileFailure(400,"VALIDATION_ERROR","Supply profile fields to save.");
  // Validate into a detached copy so invalid input cannot partially mutate a tracked aggregate.
  var name=row.Name;var phone=row.ContactPhone;
  var career=UserProfileService.CareerFields.ToDictionary(x=>x.Value,x=>(string?)typeof(UserCareerProfile).GetProperty(x.Value)!.GetValue(row.Career));
  var present=row.CareerPresent;
  foreach(var (key,input) in fields)
  {
   var value=input?.Trim();if(value?.Length==0)value=null;
   if(value?.Any(c=>char.IsControl(c)&&!(key=="professionalSummary"&&c is '\r' or '\n' or '\t'))==true)throw Invalid("Profile text contains unsupported control characters.");
   if(key=="name"){if(value is null||value.Length>80)throw Invalid("Name is required (maximum 80 characters).");name=value;}
   else if(key=="phone"){if(value is null||value.Length is <8 or >25)throw Invalid("Contact phone must contain 8 to 25 characters.");phone=value;}
   else if(UserProfileService.CareerFields.TryGetValue(key,out var property))
   {
    if(key=="professionalSummary"&&value?.Length>4000)throw Invalid("Professional summary exceeds 4000 characters.");
    if(key.EndsWith("Url",StringComparison.Ordinal)&&value is not null&&!Uri.TryCreate(value,UriKind.Absolute,out _))throw Invalid("Provide an absolute URL or leave it empty.");
    career[property]=value;present=true;
   }
   else throw Invalid("Unsupported profile field.");
  }
  if(string.IsNullOrEmpty(name)||phone.Length is <8 or >25)throw Invalid("Name and contact phone are required.");
  row.Name=name;row.ContactPhone=phone;row.Career.UserId=row.UserId;row.CareerPresent=present;
  foreach(var (field,value) in career)typeof(UserCareerProfile).GetProperty(field)!.SetValue(row.Career,value);
  row.Version=Guid.NewGuid();
 }
 private static ProfileFailure Invalid(string message)=>new(400,"VALIDATION_ERROR",message);
}
