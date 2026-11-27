using Microsoft.EntityFrameworkCore;
using Wusool.Infrastructure.Persistence;
using Wusool.Domain.Schema.Administration;
namespace Wusool.Web.Configuration;
public interface IPortalMaintenance
{
 Task<string?> Message(string scope,CancellationToken ct);
}
public sealed class SqlPortalMaintenance(WusoolDbContext db,Microsoft.Extensions.Caching.Memory.IMemoryCache cache,DataChangeVersion version):IPortalMaintenance
{
 sealed record Slot(DateTimeOffset StartsAt,DateTimeOffset? EndsAt,string Message,Guid Id);
 // Checked on every portal request: the enabled windows are cached until any related write (or 5 minutes),
 // and "active now" is decided from the cached list, so windows still start and end on time.
 public async Task<string?> Message(string scope,CancellationToken ct)
 {
  var key=("maintenance-windows",scope,version.Current);
  if(!Microsoft.Extensions.Caching.Memory.CacheExtensions.TryGetValue(cache,key,out List<Slot>? slots)||slots is null)
  {
   slots=await db.Set<MaintenanceWindow>().AsNoTracking().Where(w=>w.Scope==scope&&w.Enabled&&(w.EndsAt==null||w.EndsAt>DateTimeOffset.UtcNow)).Select(w=>new Slot(w.StartsAt,w.EndsAt,w.Message,w.Id)).ToListAsync(ct);
   Microsoft.Extensions.Caching.Memory.CacheExtensions.Set(cache,key,slots,TimeSpan.FromMinutes(5));
  }
  var now=DateTimeOffset.UtcNow;
  return slots.Where(w=>w.StartsAt<=now&&(w.EndsAt==null||w.EndsAt>now)).OrderByDescending(w=>w.StartsAt).ThenBy(w=>w.Id).Select(w=>w.Message).FirstOrDefault();
 }
}
public static class PortalMaintenanceHosting
{
 public static IApplicationBuilder UsePortalMaintenance(this IApplicationBuilder app)=>app.Use(async(context,next)=>{
  var path=context.Request.Path.Value??"";string? scope=null;
  if(path.StartsWith("/user/html/",StringComparison.Ordinal)||path.StartsWith("/user/actions/",StringComparison.Ordinal)||path.StartsWith("/api/users/",StringComparison.Ordinal))scope="user";
  else if(path.StartsWith("/org/html/",StringComparison.Ordinal)||path.StartsWith("/org/actions/",StringComparison.Ordinal)||path.StartsWith("/api/organizations/me/",StringComparison.Ordinal))scope="organization";
  else if(path.StartsWith("/visitor/html/",StringComparison.Ordinal))scope="visitor";
  else if(path.StartsWith("/api/",StringComparison.Ordinal)&&!path.StartsWith("/api/auth/",StringComparison.Ordinal)&&!path.StartsWith("/api/admin/",StringComparison.Ordinal)&&
   context.GetEndpoint()?.Metadata.GetOrderedMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>().Count>0&&context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>()==null)
   scope=context.User.IsInRole("User")?"user":context.User.IsInRole("Organization")?"organization":null;
  // Sign-in/recovery/sign-out and Admin remain accessible. Never bypass downstream authorization.
  var trackingEnd=path.StartsWith("/user/actions/outdoor/",StringComparison.Ordinal)&&path.EndsWith("/end",StringComparison.Ordinal);
  if(scope==null||context.User.IsInRole("Admin")||trackingEnd||new[]{"login.html","register.html","forgot-password.html","reset-password.html"}.Any(p=>path.EndsWith(p,StringComparison.Ordinal))){await next();return;}
  string? message;try{message=await context.RequestServices.GetRequiredService<IPortalMaintenance>().Message(scope,context.RequestAborted);}catch(Exception e)when(e is System.Data.Common.DbException or InvalidOperationException){context.Response.StatusCode=503;await context.Response.WriteAsync("Portal availability could not be verified.");return;}
  if(message==null){await next();return;}context.Response.StatusCode=503;context.Response.Headers.CacheControl="no-store";context.Response.Headers.RetryAfter="60";
  if(path.StartsWith("/api/",StringComparison.Ordinal))await context.Response.WriteAsJsonAsync(new{code="PORTAL_MAINTENANCE",message});else{context.Response.ContentType="text/plain; charset=utf-8";await context.Response.WriteAsync(message);}
 });
}
