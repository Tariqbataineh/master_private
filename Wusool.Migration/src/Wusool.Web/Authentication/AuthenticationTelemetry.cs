using System.Data.Common;
using Wusool.Domain.Schema.Security;
using Wusool.Infrastructure.Persistence;
namespace Wusool.Web.Authentication;
// Best-effort telemetry only: never stores submitted emails/passwords, tokens, cookies, headers or IPs.
public interface IAuthenticationTelemetry{Task Record(string name,string? userId,string correlation,CancellationToken ct);}
public sealed class AuthenticationTelemetry(WusoolDbContext db,ILogger<AuthenticationTelemetry> logger):IAuthenticationTelemetry
{
 public async Task Record(string name,string? userId,string correlation,CancellationToken ct){try{db.Add(new SecurityEvent{UserId=userId,ActorId=userId,Event=name,OccurredAt=DateTimeOffset.UtcNow,CorrelationId=correlation.Length<=100?correlation:null});await db.SaveChangesAsync(ct);}catch(Exception e)when(e is DbException or Microsoft.EntityFrameworkCore.DbUpdateException){logger.LogWarning("Authentication telemetry unavailable ({Type}). Authentication decisions were not changed.",e.GetType().Name);}}
}
