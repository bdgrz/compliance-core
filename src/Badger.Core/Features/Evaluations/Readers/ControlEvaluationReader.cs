using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.History;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evaluations.Projections;
using Badger.Features.Evaluations.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Events;
using Badger.Features.Evaluations.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evaluations.Readers;

/// <summary>
///     Reads evaluations from their own owner streams. A program's evaluations are discovered from the committed
///     facts of the tenant's evaluation area, never from a projection, and retest relationships are composed from the
///     retests' own start facts, each verified against the exact accepting review of its predecessor. Every step,
///     submission and review is verified immutable content.
/// </summary>
public sealed class ControlEvaluationReader(IAggregateReader reader, IDomainEventReader events,
    IImmutableContentStore content)
{
    /// <summary>Opens one evaluation stream and folds it, optionally selecting a logical operation.</summary>
    internal async ValueTask<(ControlEvaluation Owner, ControlEvaluationState? State)> ReadAsync(Uuid tenantId,
        Uuid evaluationId, Uuid selectedLogicalId = default, CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new ControlEvaluation(tenantId, evaluationId, selectedLogicalId), ct)
            .ConfigureAwait(false);
        return (owner, await ReadStateAsync(owner, ct).ConfigureAwait(false));
    }

    internal async ValueTask<ControlEvaluationState?> ReadStateAsync(ControlEvaluation owner, CancellationToken ct)
    {
        var facts = await ControlEvaluationHistory.ReadAsync(events, owner, ct).ConfigureAwait(false);
        return await ControlEvaluationFold.ReadAsync(facts, content, owner.TenantId, ct).ConfigureAwait(false);
    }

    /// <summary>The evaluation of a program and control with its retests composed, or null when there is none.</summary>
    public async ValueTask<ControlEvaluationView?> ReadViewAsync(Uuid tenantId, Uuid programId, Uuid controlId,
        Uuid evaluationId, CancellationToken ct = default)
    {
        var (owner, state) = await ReadAsync(tenantId, evaluationId, default, ct).ConfigureAwait(false);
        if (state is null || !owner.Belongs(programId, controlId))
            return null;
        var (retests, next) = await ReadRetestsAsync(state, ct).ConfigureAwait(false);
        return state.ToView([.. retests.Select(retest => Verified(retest, state))]) with
        {
            NextRetestEvaluationId = next,
        };
    }

    /// <summary>
    ///     The retests of an evaluation in start order and the id the next one must use, or null while none can start: the
    ///     evaluation needs no retest, its latest retest is still open, or one passed. Each retest has the derived id of
    ///     its attempt, so they are read by identity. An id that an unrelated evaluation already took is skipped.
    /// </summary>
    internal ValueTask<(IReadOnlyList<ControlEvaluationState> Retests, Uuid? Next)> ReadRetestsAsync(
        ControlEvaluationState predecessor, CancellationToken ct) => FollowRetestsAsync(predecessor, async id =>
            (await ReadAsync(predecessor.TenantId, id, default, ct).ConfigureAwait(false)).State);

    static async ValueTask<(IReadOnlyList<ControlEvaluationState> Retests, Uuid? Next)> FollowRetestsAsync(
        ControlEvaluationState predecessor, Func<Uuid, ValueTask<ControlEvaluationState?>> read)
    {
        var retests = new List<ControlEvaluationState>();
        if (!ControlEvaluationRules.NeedsRetest(predecessor))
            return (retests, null);
        for (var attempt = 1; ; attempt++)
        {
            var id = ControlEvaluation.RetestIdFor(predecessor.EvaluationId, attempt);
            var retest = await read(id).ConfigureAwait(false);
            if (retest is null)
                return (retests, id);
            if (retest.RetestOfEvaluationId != predecessor.EvaluationId)
                continue;
            retests.Add(retest);
            if (retest.Passed || retest.State is not (ControlEvaluationStates.Accepted or ControlEvaluationStates.Cancelled))
                return (retests, null);
        }
    }

    /// <summary>Reads every evaluation of the program with the fence of the facts it was folded from.</summary>
    public async ValueTask<ControlEvaluationSnapshot> ReadProgramAsync(Uuid tenantId, Uuid programId,
        CancellationToken ct = default)
    {
        var (sequence, fence) = await ReadStatesAsync(tenantId, programId, null, ct).ConfigureAwait(false);
        var states = sequence.ToDictionary(static state => state.EvaluationId);
        var retests = new Dictionary<Uuid, List<ControlEvaluationState>>();
        foreach (var state in sequence.Where(static state => state.RetestOfEvaluationId is not null))
        {
            var predecessor = states.GetValueOrDefault(state.RetestOfEvaluationId!.Value) ??
                              throw new InvalidOperationException("A retest names an evaluation that does not exist.");
            if (!retests.TryGetValue(predecessor.EvaluationId, out var list))
                retests[predecessor.EvaluationId] = list = [];
            list.Add(Verified(state, predecessor));
        }

        var views = new List<ControlEvaluationView>(sequence.Count);
        foreach (var state in sequence)
        {
            var (_, next) = await FollowRetestsAsync(state, id => ValueTask.FromResult(states.GetValueOrDefault(id)))
                .ConfigureAwait(false);
            views.Add(state.ToView(retests.GetValueOrDefault(state.EvaluationId) ?? []) with
            {
                NextRetestEvaluationId = next,
            });
        }

        return new ControlEvaluationSnapshot(views, fence);
    }

    /// <summary>
    ///     The folded state of every evaluation of the program in the order of their first facts. When
    ///     <paramref name="receiptCut" /> is given, only its authenticated broker-receipt prefix is folded.
    ///     Without that explicit close cut, <paramref name="through" /> preserves the Type I occurrence-date selection.
    ///     The fence always covers every fact of the program, so a later write changes it.
    /// </summary>
    internal ValueTask<(IReadOnlyList<ControlEvaluationState> States, SourceFence Fence)> ReadStatesAsync(
        Uuid tenantId, Uuid programId, DateTimeOffset? through, CancellationToken ct = default) =>
        ReadStatesAsync(tenantId, programId, through, null, ct);

    internal async ValueTask<(IReadOnlyList<ControlEvaluationState> States, SourceFence Fence)> ReadStatesAsync(
        Uuid tenantId, Uuid programId, DateTimeOffset? through, RecordedSourceReceiptCut? receiptCut, CancellationToken ct = default)
    {
        var order = new List<string>();
        var streams = new Dictionary<string, List<DomainEvent>>(StringComparer.Ordinal);
        var facts = 0L;
        Uuid? last = null;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(tenantId.ToString(),
                           ControlEvaluation.Area), EventCursor.Start, ct).ConfigureAwait(false))
        {
            if (record.Event.Metadata.IsAudit)
                continue;
            var key = record.Stream.Resource;
            if (!streams.TryGetValue(key, out var stream))
            {
                stream = [];
                streams[key] = stream;
                order.Add(key);
            }

            facts++;
            last = record.Event.Metadata.EventId;
            if (receiptCut is not null)
            {
                if (receiptCut.TenantId != tenantId || receiptCut.RecordedThrough != through)
                    throw new ImmutableContentIntegrityException("The evaluation receipt selection has another exact scope or cutoff.");
                if (!await receiptCut.IncludesAsync(record, ct).ConfigureAwait(false))
                    continue;
            }
            else if (through is { } limit && record.Event.Metadata.OccurredOn > limit)
                continue;
            stream.Add(record.Event);
        }

        var sequence = new List<ControlEvaluationState>();
        foreach (var key in order)
        {
            var state = await ControlEvaluationFold.ReadAsync(streams[key], content, tenantId, ct)
                .ConfigureAwait(false);
            if (state is not null && state.ProgramId == programId)
                sequence.Add(state);
        }

        return (sequence, new SourceFence(facts, last));
    }

    /// <summary>A control's evaluations, newest first.</summary>
    public async ValueTask<IReadOnlyList<ControlEvaluationView>> ReadControlAsync(Uuid tenantId, Uuid programId,
        Uuid controlId, CancellationToken ct = default) =>
        (await ReadProgramAsync(tenantId, programId, ct).ConfigureAwait(false)).ReadControl(controlId);

    /// <summary>
    ///     A retest's lineage must name the exact accepting review of its predecessor: the event id and aggregate
    ///     version recorded when the retest started. Anything else fails closed.
    /// </summary>
    static ControlEvaluationState Verified(ControlEvaluationState retest, ControlEvaluationState predecessor)
    {
        if (retest.RetestPredecessor is not { } proof || predecessor.AcceptingFact is not { } accepting ||
            proof.Stream.Resource != predecessor.EvaluationId.ToString() || proof.EventId != accepting.EventId ||
            proof.AggregateVersion != accepting.AggregateVersion || retest.ControlId != predecessor.ControlId)
            throw new InvalidOperationException(
                "A retest does not name the exact accepting review of its predecessor evaluation.");
        return retest;
    }
}
