
using Microsoft.EntityFrameworkCore;
using Wusool.Domain.Bookings;
using Wusool.Infrastructure.Persistence;

namespace Wusool.Web.Tracking;

// Precise position is removed after 60 seconds without updates,
// expiry, or booking closure.
// Session metadata expires after 24 hours.
public sealed class TrackingRetention(
    IServiceScopeFactory scopes) : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(30));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopes.CreateScope();

                    var db = scope.ServiceProvider
                        .GetRequiredService<WusoolDbContext>();

                    var now = DateTimeOffset.UtcNow;

                    var rows = await db.Set<OutdoorTrackingSession>()
                        .Where(s =>
                            s.State == "active" &&
                            (
                                s.ExpiresAt <= now ||
                                s.ReceivedAt < now.AddSeconds(-60) ||
                                db.Set<Booking>().Any(b =>
                                    b.Id == s.BookingId &&
                                    (
                                        b.Status != "confirmed" ||
                                        b.JourneyState != "on-the-way" ||
                                        b.IsDeleted
                                    )
                                )
                            ))
                        .OrderBy(s => s.ExpiresAt)
                        .Take(100)
                        .ToListAsync(stoppingToken);

                    foreach (var row in rows)
                    {
                        OutdoorTracking.Clear(row, "expired");
                    }

                    await db.SaveChangesAsync(stoppingToken);

                    var old = await db.Set<OutdoorTrackingSession>()
                        .Where(s =>
                            s.State != "active" &&
                            s.EndedAt < now.AddHours(-24))
                        .OrderBy(s => s.EndedAt)
                        .Take(100)
                        .ToListAsync(stoppingToken);

                    db.RemoveRange(old);

                    await db.SaveChangesAsync(stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex) when (
                    ex is System.Data.Common.DbException ||
                    ex is DbUpdateException)
                {
                    // SQL or tracking schema unavailable.
                    // Never use a simulated fallback.
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal application shutdown.
        }
    }
}
