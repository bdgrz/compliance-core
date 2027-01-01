using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Processes.Processes;

/// <summary>Resumes overdue non-terminal process records of every registered kind once a minute.</summary>
public sealed class ProcessSweep(IServiceScopeFactory scopes, ProcessCatalog catalog, TimeProvider clock,
    ILogger<ProcessSweep>? logger = null)
    : BackgroundService
{
    static readonly Action<ILogger, string, string, Uuid, Uuid, Exception?> RecordRecoveryFailed =
        LoggerMessage.Define<string, string, Uuid, Uuid>(LogLevel.Warning, new EventId(1, nameof(RecordRecoveryFailed)),
            "Process recovery failed for {ProcessKind} in {Realm} at {RootOperationId}/{SourceId}.");
    static readonly Action<ILogger, Exception?> SweepRecoveryFailed = LoggerMessage.Define(LogLevel.Warning,
        new EventId(2, nameof(SweepRecoveryFailed)), "Process recovery sweep failed and will retry.");

    /// <summary>Interval between sweeps.</summary>
    public static TimeSpan Interval { get; } = TimeSpan.FromSeconds(60);

    /// <summary>Records resumed per kind per sweep.</summary>
    public const int Batch = 100;

    /// <summary>Resumes every overdue record once; exposed for tests and for the timer loop.</summary>
    public async Task<int> SweepOnceAsync(CancellationToken ct)
    {
        var resumed = 0;
        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IProcessRecordStore>();
        var driver = scope.ServiceProvider.GetRequiredService<ProcessDriver>();
        var worker = $"sweep:{Environment.MachineName}:{Environment.ProcessId}";
        foreach (var definition in catalog.Definitions)
        {
            var due = await store.ScanPendingAsync(definition.Name, clock.GetUtcNow(), Batch, ct).ConfigureAwait(false);
            foreach (var key in due)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    await driver.RunAsync(key, worker, new RequestDispatchContext(RequestActor.System), ct)
                        .ConfigureAwait(false);
                    resumed++;
                }
                catch (ProcessConcurrencyException)
                {
                    // Another worker advanced the record; it is no longer ours to resume.
                }
                catch (Exception exception) when (exception is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    // Leave this record due for retry while allowing independent records in the batch to recover.
                    if (logger is not null)
                        RecordRecoveryFailed(logger, key.ProcessKind, key.Realm, key.RootOperationId, key.SourceId, exception);
                }
            }
        }

        return resumed;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await SweepOnceAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                // A failed sweep is retried on the next tick; records keep their own due times.
                if (logger is not null)
                    SweepRecoveryFailed(logger, exception);
            }
        }
    }
}
