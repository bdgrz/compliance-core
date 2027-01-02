using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Reactors;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Processes.Processes;

/// <summary>
/// Dispatches the receivers of a process record in stage order under a worker lease, advancing the record by CAS
/// after every receiver outcome. Transient failures set the next due time until the attempt limit is
/// reached; then, like conflicting intent or an invalid proof, they quarantine for an operator to resume or abort; supersession completes; an abort fences through the abort receivers before settle/release stages.
/// Receiver command ids are deterministic from the source fact, receiver, target and episode, so a crash after a
/// receiver succeeded and before the CAS replays the identical command on resume.
/// </summary>
public sealed class ProcessDriver(IProcessRecordStore store, IRequestBus bus, ProcessCatalog catalog,
    TimeProvider clock, IServiceProvider services, ProcessDriverOptions? options = null)
{
    readonly int _transientAttemptLimit = (options ?? new ProcessDriverOptions()).TransientAttemptLimit;

    /// <summary>How long one worker holds a record before another may resume it.</summary>
    public static TimeSpan LeaseDuration { get; } = TimeSpan.FromSeconds(30);

    /// <summary>Delay before a transiently failed step is due again.</summary>
    public static TimeSpan RetryDelay { get; } = TimeSpan.FromSeconds(15);

    /// <summary>Resumes the record until it is terminal, waits on a transient failure, or loses its lease.</summary>
    public async Task<ProcessRecord> RunAsync(ProcessKey key, string worker, IExecutionContext parent,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(worker);
        ArgumentNullException.ThrowIfNull(parent);
        var definition = catalog.Get(key.ProcessKind);
        var record = await store.ReadAsync(key, ct).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Process {key} does not exist.");
        while (!record.IsTerminal)
        {
            ct.ThrowIfCancellationRequested();
            var now = clock.GetUtcNow();
            if (record.Lease is { } lease && lease.Worker != worker && lease.Until > now)
                return record;
            record = await store.ReplaceAsync(record with { Lease = new ProcessLease(worker, now + LeaseDuration) },
                record.Version, ct).ConfigureAwait(false);
            var step = NextStep(definition, record);
            if (step is null)
            {
                record = await store.ReplaceAsync(record with
                {
                    State = record.State == ProcessState.Aborting ? ProcessState.Aborted : ProcessState.Completed,
                    Lease = null,
                }, record.Version, ct).ConfigureAwait(false);
                break;
            }

            IRequest<Features.Processes.Models.ReceiverOutcome>? command;
            try
            {
                command = await definition.CreateReceiver(step, services, ct).ConfigureAwait(false);
            }
            catch (SourceFactVerificationException exception)
            {
                // The facts a receiver is built from are not readable or not provable yet; broker reads can lag.
                return await store.ReplaceAsync(Failed(record, now, true,
                    $"{step.Receiver}: source not provable yet: {exception.Message}"), record.Version, ct)
                    .ConfigureAwait(false);
            }
            catch (ProcessStepRefusedException exception)
            {
                return await store.ReplaceAsync(Failed(record, now, exception.Error.IsTransient,
                    $"{step.Receiver}: {exception.Error.Kind} {exception.Error.Message}"), record.Version, ct)
                    .ConfigureAwait(false);
            }
            catch (ImmutableContentIntegrityException exception)
            {
                return await store.ReplaceAsync(Failed(record, now, exception is ImmutableContentUnavailableException,
                    $"{step.Receiver}: content cannot be verified: {exception.Message}"), record.Version, ct)
                    .ConfigureAwait(false);
            }

            if (command is null)
            {
                record = await Advance(record, step, definition, null, ct).ConfigureAwait(false);
                continue;
            }

            var result = await bus.SendAsync(command, parent, ct).ConfigureAwait(false);
            if (!result.IsSuccess)
            {
                var error = result.Error!;
                return await store.ReplaceAsync(Failed(record, now, error.IsTransient,
                    $"{step.Receiver}: {error.Kind} {error.Message}"), record.Version, ct).ConfigureAwait(false);
            }

            // An already fenced or settled receiver completes only its cleanup step; every remaining cleanup
            // target still needs its exact fence/settlement before the process can become terminal.
            if (result.Value is Features.Processes.Models.ReceiverOutcome.Superseded superseded &&
                record.State != ProcessState.Aborting && step.Stage is not ("settle" or "release"))
            {
                record = await store.ReplaceAsync(record with
                {
                    State = ProcessState.Completed,
                    Lease = null,
                    Note = $"{step.Receiver} superseded: {superseded.Reason}",
                }, record.Version, ct).ConfigureAwait(false);
                break;
            }

            if (result.Value is Features.Processes.Models.ReceiverOutcome.Rejected rejected)
            {
                // The operation can never proceed: fence through the abort receivers, then settle what was held.
                record = await store.ReplaceAsync(record with
                {
                    State = record.State == ProcessState.Aborting ? ProcessState.Quarantined : ProcessState.Aborting,
                    AbortIndex = record.State == ProcessState.Aborting ? record.AbortIndex : 0,
                    Attempts = 0,
                    Lease = null,
                    NextDueAt = now,
                    Note = $"{step.Receiver} rejected: {rejected.Reason}",
                    Quarantine = record.State == ProcessState.Aborting ? new ProcessQuarantineEntry(now, true) : null,
                }, record.Version, ct).ConfigureAwait(false);
                if (record.State == ProcessState.Quarantined)
                    break;
                continue;
            }

            record = await Advance(record, step, definition, result.Value switch
            {
                Features.Processes.Models.ReceiverOutcome.Applied applied => applied.Fact,
                Features.Processes.Models.ReceiverOutcome.Replayed replayed => replayed.Fact,
                _ => null,
            }, ct).ConfigureAwait(false);
        }

        return record;
    }

    /// <summary>
    ///     Requests an abort: abort receivers fence first, then only settle/release stages run. A process quarantined
    ///     on its way forward is aborted too, so a cancellation still releases what it held; one quarantined while
    ///     aborting stays with the operator.
    /// </summary>
    public async Task<ProcessRecord> AbortAsync(ProcessKey key, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        var record = await store.ReadAsync(key, ct).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Process {key} does not exist.");
        var quarantinedForward = record is { State: ProcessState.Quarantined, Quarantine: not { WhileAborting: true } };
        if ((record.IsTerminal || record.State == ProcessState.Aborting) && !quarantinedForward)
            return record;
        return await store.ReplaceAsync(record with
        {
            State = ProcessState.Aborting,
            Attempts = 0,
            Lease = null,
            NextDueAt = clock.GetUtcNow(),
            Note = "abort requested",
            Quarantine = null,
        }, record.Version, ct).ConfigureAwait(false);
    }

    /// <summary>
    ///     Applies an operator's recorded decision to the exact quarantine it names. The record becomes due at once and the
    ///     sweep continues it. A record that already left that quarantine is returned unchanged, so a repeat is harmless.
    /// </summary>
    public async Task<ProcessRecord> ResolveQuarantineAsync(ProcessKey key, long quarantinedVersion, bool abort,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        var record = await store.ReadAsync(key, ct).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Process {key} does not exist.");
        if (record.State != ProcessState.Quarantined || record.Version != quarantinedVersion)
            return record;
        // An abort that was already running continues from its own cursor; it never returns to the forward stages.
        var aborting = abort || record.Quarantine is { WhileAborting: true };
        return await store.ReplaceAsync(record with
        {
            State = aborting ? ProcessState.Aborting : ProcessState.Pending,
            Attempts = 0,
            Lease = null,
            NextDueAt = clock.GetUtcNow(),
            Note = abort ? "abort requested by an operator" : "resumed by an operator",
            Quarantine = null,
        }, record.Version, ct).ConfigureAwait(false);
    }

    ProcessRecord Failed(ProcessRecord record, DateTimeOffset now, bool transient, string note)
    {
        var attempts = record.Attempts + 1;
        return transient && attempts < _transientAttemptLimit
            ? record with { Attempts = attempts, Lease = null, NextDueAt = now + RetryDelay, Note = note }
            : record with
            {
                Attempts = attempts,
                Lease = null,
                State = ProcessState.Quarantined,
                Note = transient ? $"{note} (stopped after {attempts} attempts)" : note,
                Quarantine = new ProcessQuarantineEntry(now, record.State == ProcessState.Aborting),
            };
    }

    /// <summary>The next (stage, receiver, target) to dispatch, or null when the record is finished.</summary>
    public static ProcessStep? NextStep(ProcessDefinition definition, ProcessRecord record)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(record);
        if (record.State == ProcessState.Aborting && record.AbortIndex < definition.Abort.Count)
            return Step(record, "abort", definition.Abort[record.AbortIndex], null);
        for (var stage = record.StageIndex; stage < definition.Stages.Count; stage++)
        {
            var current = definition.Stages[stage];
            if (record.State == ProcessState.Aborting && !current.RunsAfterAbort)
                continue;
            var receiver = stage == record.StageIndex ? record.ReceiverIndex : 0;
            if (receiver >= current.Receivers.Count)
                continue;
            if (!current.IsPerTarget || record.Targets.Count == 0)
                return Step(record, current.Stage, current.Receivers[receiver], null);
            var target = stage == record.StageIndex && receiver == record.ReceiverIndex ? record.TargetIndex : 0;
            return Step(record, current.Stage, current.Receivers[receiver], record.Targets[target]);
        }

        return null;
    }

    static ProcessStep Step(ProcessRecord record, string stage, string receiver, string? target) =>
        new(record, stage, receiver, target,
            EffectIdentity.CommandId(record.Source.EventId, $"{record.Key.ProcessKind}:{receiver}", target ?? "-",
                record.Episode));

    async Task<ProcessRecord> Advance(ProcessRecord record, ProcessStep step, ProcessDefinition definition,
        NativeFactReference? produced, CancellationToken ct)
    {
        ProcessRecord next;
        if (step.Stage == "abort")
        {
            next = record with { AbortIndex = record.AbortIndex + 1 };
        }
        else
        {
            var stageIndex = definition.Stages.ToList().FindIndex(s => s.Stage == step.Stage);
            var stage = definition.Stages[stageIndex];
            var receiverIndex = stage.Receivers.ToList().IndexOf(step.Receiver);
            next = NextCursor(record, stage, stageIndex, receiverIndex, step.Target);
        }

        if (produced is not null)
            next = next with
            {
                Facts = new Dictionary<string, NativeFactReference>(next.Facts, StringComparer.Ordinal)
                {
                    [ProcessRecord.FactKey(step.Receiver, step.Target)] = produced,
                },
            };
        return await store.ReplaceAsync(next with { Attempts = 0, Note = null }, record.Version, ct).ConfigureAwait(false);
    }

    /// <summary>Moves the cursor past the step just completed, receiver by receiver or target by target.</summary>
    static ProcessRecord NextCursor(ProcessRecord record, ProcessStageDefinition stage, int stageIndex,
        int receiverIndex, string? target)
    {
        var targetIndex = target is null ? record.Targets.Count : record.Targets.ToList().IndexOf(target) + 1;
        if (stage.IsInterleaved && target is not null)
        {
            // Targets are the outer loop: every receiver sees a target before the next target is offered.
            if (receiverIndex + 1 < stage.Receivers.Count)
                return record with { StageIndex = stageIndex, ReceiverIndex = receiverIndex + 1, TargetIndex = targetIndex - 1 };
            return targetIndex < record.Targets.Count
                ? record with { StageIndex = stageIndex, ReceiverIndex = 0, TargetIndex = targetIndex }
                : record with { StageIndex = stageIndex + 1, ReceiverIndex = 0, TargetIndex = 0 };
        }

        return stage.IsPerTarget && targetIndex < record.Targets.Count
            ? record with { StageIndex = stageIndex, ReceiverIndex = receiverIndex, TargetIndex = targetIndex }
            : receiverIndex + 1 < stage.Receivers.Count
                ? record with { StageIndex = stageIndex, ReceiverIndex = receiverIndex + 1, TargetIndex = 0 }
                : record with { StageIndex = stageIndex + 1, ReceiverIndex = 0, TargetIndex = 0 };
    }
}
