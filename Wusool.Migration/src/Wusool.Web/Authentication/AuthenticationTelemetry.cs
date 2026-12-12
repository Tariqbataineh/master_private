using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Schema.Security;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.Authentication;
// Best-effort telemetry only: never stores submitted emails/passwords, tokens, cookies, headers or IPs.
public interface IAuthenticationTelemetry{Task Record(string name,string? userId,string correlation,CancellationToken ct);}
public sealed class AuthenticationTelemetry(WusoolDbContext db,ILogger<AuthenticationTelemetry> logger):IAuthenticationTelemetry
{
 public async Task Record(string name,string? userId,string correlation,CancellationToken ct)
 {
  if (ct.IsCancellationRequested) return;

  var entry = db.Add(new SecurityEvent
  {
   UserId = userId,
   ActorId = userId,
   Event = name,
   OccurredAt = DateTimeOffset.UtcNow,
   CorrelationId = correlation.Length <= 100 ? correlation : null
  });

  try
  {
   await db.SaveChangesAsync(ct);
  }
  catch (OperationCanceledException) when (ct.IsCancellationRequested)
  {
   entry.State = EntityState.Detached;
  }
  catch (Exception e) when (e is DbException or DbUpdateException)
  {
   entry.State = EntityState.Detached;
   logger.LogWarning("Authentication telemetry unavailable ({Type}). Authentication decisions were not changed.",e.GetType().Name);
  }
 }
}
