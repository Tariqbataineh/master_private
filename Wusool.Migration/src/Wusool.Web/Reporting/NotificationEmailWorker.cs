
using Wusool.Infrastructure.Profiles;

namespace Wusool.Web.Reporting;

public sealed class NotificationEmailWorker(
    IServiceScopeFactory scopes,
    ILogger<NotificationEmailWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));

        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                try
                {
                    using var scope = scopes.CreateScope();

                    var dispatcher = scope.ServiceProvider
                        .GetRequiredService<OrganizationApprovalEmail>();

                    await dispatcher.Dispatch(ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogWarning(
                        ex,
                        "Notification email dispatch unavailable; no delivery success claimed."
                    );
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Normal application shutdown.
        }
    }
}
