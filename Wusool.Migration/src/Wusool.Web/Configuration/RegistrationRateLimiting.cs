using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Wusool.Web.Configuration;

public static class RegistrationRateLimiting
{
    public static void AddRegistrationRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options=>{
            options.AddPolicy("ai-vision",context=>RateLimitPartition.GetFixedWindowLimiter(context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value??"anonymous",_=>new FixedWindowRateLimiterOptions{PermitLimit=4,Window=TimeSpan.FromMinutes(1),QueueLimit=0,AutoReplenishment=true}));
            // Organization branch analysis ("analyze all" runs one request per branch; the local AI itself is serialized).
            options.AddPolicy("ai-insight",context=>RateLimitPartition.GetFixedWindowLimiter(context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value??"anonymous",_=>new FixedWindowRateLimiterOptions{PermitLimit=30,Window=TimeSpan.FromMinutes(10),QueueLimit=0,AutoReplenishment=true}));
            options.AddPolicy("client-incidents",context=>RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value??context.Connection.RemoteIpAddress?.ToString()??"anonymous",
                _=>new FixedWindowRateLimiterOptions{PermitLimit=10,Window=TimeSpan.FromMinutes(1),QueueLimit=0,AutoReplenishment=true}));
            options.AddPolicy("authentication",context=>RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString()??"unavailable-remote-address",
                _=>new FixedWindowRateLimiterOptions{PermitLimit=30,Window=TimeSpan.FromMinutes(1),QueueLimit=0,AutoReplenishment=true}));
            options.AddPolicy("user-registration",context=>RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString()??"unavailable-remote-address",
                _=>new FixedWindowRateLimiterOptions{PermitLimit=10,Window=TimeSpan.FromMinutes(10),QueueLimit=0,AutoReplenishment=true}));
            options.OnRejected=async(context,ct)=>{
                if(context.Lease.TryGetMetadata(MetadataName.RetryAfter,out var retry))context.HttpContext.Response.Headers.RetryAfter=Math.Ceiling(retry.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                await ApiProblems.WriteAsync(context.HttpContext,429);
            };
        });
    }
}
