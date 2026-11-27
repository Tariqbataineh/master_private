using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Administration;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.Configuration;
public sealed class SafeIncidentRecorder(IServiceScopeFactory scopes,ILogger<SafeIncidentRecorder> logger)
{
 public async Task Record(string? route,string correlation,CancellationToken ct){try{using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();db.Add(new RuntimeIncident{Code="UNHANDLED_SERVER_ERROR",CorrelationId=correlation.Length<=100?correlation:"unavailable",Route=route?.Length<=500?route:null,OccurredAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync(ct);}catch(Exception e)when(e is System.Data.Common.DbException or DbUpdateException or InvalidOperationException){logger.LogWarning("Incident persistence unavailable ({Type}); no stored-history claim.",e.GetType().Name);}}
}
public static class IncidentCapture
{
 public static IApplicationBuilder UseSafeIncidentCapture(this IApplicationBuilder app) =>
  app.Use(async (context, next) =>
  {
   try
   {
    await next();
   }
   catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
   {
    // End abandoned requests without treating cancellation as a passed schema check.
    if (!context.Response.HasStarted)
     context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
   }
   catch (Exception e) when (e is not OperationCanceledException)
   {
    var route = (context.GetEndpoint() as Microsoft.AspNetCore.Routing.RouteEndpoint)?.RoutePattern.RawText;
    await context.RequestServices.GetRequiredService<SafeIncidentRecorder>()
     .Record(route, context.TraceIdentifier, CancellationToken.None);
    throw;
   }
  });
}
