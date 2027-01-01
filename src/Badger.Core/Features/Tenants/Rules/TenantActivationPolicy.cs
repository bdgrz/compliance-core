using System.Collections.Concurrent;
using System.Diagnostics;
using Cntryl.Portia;
using Microsoft.Extensions.Logging;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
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
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
namespace Badger.Features.Tenants.Rules;

/// <summary>
///     The failure policy of the per-tenant activation reactors (#430). A transient failure, such
///     as a permission projection that has not caught up, is retried locally for
///     <see cref="LocalRetryWindow" /> and then returned to Portia's durable replay with the
///     checkpoint unchanged. Those workloads register <see cref="WorkloadFailureAttemptLimit" />,
///     so a prolonged outage for one tenant never exhausts a failed-pass limit and never stops the
///     worker host or other tenants' workloads. A permanent (non-transient) failure is replayed
///     up to <see cref="PermanentFailureLimit" /> consecutive times in this process and then
///     abandoned: the reactor logs <c>LogActivationAbandoned</c> at error level and advances its
///     checkpoint, leaving the tenant inactive (fail closed) until an operator issues a new
///     administrator invitation.
/// </summary>
public sealed partial class TenantActivationPolicy
{
    /// <summary>Activation workloads never fault the host for consecutive failed passes.</summary>
    public const int WorkloadFailureAttemptLimit = int.MaxValue;

    readonly ConcurrentDictionary<(string Reactor, Uuid EventId), int> _permanentFailures = new();

    public TenantActivationPolicy(TimeSpan? localRetryWindow = null, int permanentFailureLimit = 20)
    {
        LocalRetryWindow = localRetryWindow ?? TimeSpan.FromSeconds(8);
        ArgumentOutOfRangeException.ThrowIfLessThan(LocalRetryWindow, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(permanentFailureLimit, 1);
        PermanentFailureLimit = permanentFailureLimit;
    }

    internal static TenantActivationPolicy Default { get; } = new();

    public TimeSpan LocalRetryWindow { get; }
    public int PermanentFailureLimit { get; }

    /// <summary>
    ///     Runs one activation reaction under the policy. A transient failure propagates for
    ///     durable replay; a permanent failure propagates until its budget is spent.
    /// </summary>
    public async ValueTask<Result> ReactAsync(string reactor, Uuid tenantId, DomainEvent trigger,
        ILogger logger, Func<CancellationToken, ValueTask<Result>> reaction, CancellationToken ct)
    {
        var key = (reactor, trigger.Metadata.EventId);
        Result result;
        try
        {
            result = await reaction(ct).ConfigureAwait(false);
        }
        catch (ReactionCommandFailedException failure)
        {
            result = Result.Failure(failure.Error);
        }

        if (result.IsSuccess)
        {
            _ = _permanentFailures.TryRemove(key, out _);
            return result;
        }
        if (result.Error.IsTransient)
            return result;

        var attempts = _permanentFailures.AddOrUpdate(key, 1, static (_, count) => count + 1);
        if (attempts < PermanentFailureLimit)
            return result;
        _ = _permanentFailures.TryRemove(key, out _);
        LogActivationAbandoned(logger, tenantId, reactor, attempts, result.Error.Kind,
            result.Error.Message);
        return Result.Success;
    }

    /// <summary>Sends the activation, retrying a transient failure within the local window.</summary>
    public async ValueTask<Result> SendActivationAsync(IRequestBus bus, ActivateTenant activation,
        IReactorContext context, ILogger logger, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        var attempts = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var result = await bus.SendAsync(activation, context, ct).ConfigureAwait(false);
            if (result.IsSuccess)
            {
                if (attempts > 0 && logger.IsEnabled(LogLevel.Information))
                {
                    var elapsedMilliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                    LogActivationRecovered(logger, activation.TenantId, attempts + 1,
                        elapsedMilliseconds);
                }
                return result;
            }
            if (!result.Error.IsTransient)
                return result;

            attempts++;
            if (attempts == 1)
                LogActivationWaiting(logger, activation.TenantId, result.Error.Kind);
            if (Stopwatch.GetElapsedTime(started) >= LocalRetryWindow)
            {
                LogActivationDeferred(logger, activation.TenantId, attempts,
                    result.Error.Kind);
                return result;
            }

            // Projection materialization can lag the source reaction. An extended lag
            // returns to Portia's durable pass retry instead of holding this pass forever.
            await Task.Delay(TimeSpan.FromMilliseconds(250), ct).ConfigureAwait(false);
        }
    }

    [LoggerMessage(EventId = 41501, Level = LogLevel.Information,
        Message = "Tenant {TenantId} activation is waiting for provisioning after {ErrorKind}.")]
    static partial void LogActivationWaiting(ILogger logger, Uuid tenantId, RequestErrorKind errorKind);

    [LoggerMessage(EventId = 41502, Level = LogLevel.Warning,
        Message = "Tenant {TenantId} activation remains pending after {Attempts} attempts and {ErrorKind}; the reaction will replay.")]
    static partial void LogActivationDeferred(ILogger logger, Uuid tenantId, int attempts,
        RequestErrorKind errorKind);

    [LoggerMessage(EventId = 41503, Level = LogLevel.Information,
        Message = "Tenant {TenantId} activation recovered on attempt {Attempt} after {ElapsedMilliseconds} ms.")]
    static partial void LogActivationRecovered(ILogger logger, Uuid tenantId, int attempt,
        double elapsedMilliseconds);

    [LoggerMessage(EventId = 41504, Level = LogLevel.Error,
        Message = "Tenant {TenantId} activation by {Reactor} was abandoned after {Attempts} permanent failures ({ErrorKind}: {Reason}); the tenant stays inactive until an operator issues a new administrator invitation.")]
    static partial void LogActivationAbandoned(ILogger logger, Uuid tenantId, string reactor,
        int attempts, RequestErrorKind errorKind, string reason);
}
