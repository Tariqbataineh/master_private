using Microsoft.AspNetCore.WebUtilities;
namespace Wusool.Web.Configuration;
public static class PublicContinuation
{
 public static string Destination(string? value){
  if(value==null||value.Length>1000||value.Any(c=>char.IsControl(c)||c is '\\' or '#' or '%'))return VisitorLoginIntegration.Destination(value);
  var parts=value.Split('?',2);var q=QueryHelpers.ParseQuery(parts.Length==2?parts[1]:"");
  if(parts[0]=="/user/html/user-dashboard.html"&&q.Count==0)return value;
  if(parts[0] is "/user/html/support-request" or "/user/html/support-request.html" && q.Count==0)return value;
  if(parts[0] is "/user/html/my-tickets" or "/user/html/my-tickets.html" && (q.Count==0||q.Count==1&&q.TryGetValue("support",out var support)&&support.Count==1&&Guid.TryParseExact(support[0],"D",out var supportId)&&supportId!=Guid.Empty))return value;
  if(parts[0]=="/user/html/plan-visit.html"&&q.Count<=1&&(q.Count==0||q.TryGetValue("id",out var ids)&&ids.Count==1&&Guid.TryParseExact(ids[0],"D",out var id)&&id!=Guid.Empty))return value;
  if(parts[0]=="/user/html/recruitment.html"&&q.Count==1&&q.TryGetValue("view",out var view)&&view.Count==1&&view[0]=="vacancies")return value;
  if(parts[0]=="/user/html/help-support.html"&&q.Count==0)return value;
  return VisitorLoginIntegration.Destination(value);
 }
}
