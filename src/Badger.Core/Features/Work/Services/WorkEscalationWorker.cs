using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Badger.Features.Work.Services;

/// <summary>Runs the overdue escalation pass at start and then once every interval.</summary>
/// <remarks>Register only in a worker host.</remarks>
public sealed partial class WorkEscalationWorker(IServiceScopeFactory scopes, TimeProvider clock,
    ILogger<WorkEscalationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(WorkEscalationSweep.Interval, clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<WorkEscalationSweep>()
                    .RunOnceAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                LogPassFailed(logger, error);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(EventId = 41524, Level = LogLevel.Error,
        Message = "The overdue work escalation pass failed; the next pass retries it.")]
    static partial void LogPassFailed(ILogger logger, Exception error);
}
