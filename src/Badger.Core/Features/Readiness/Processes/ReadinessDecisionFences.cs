using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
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
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Readiness.Services;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Processes;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Readiness.Processes;

/// <summary>
///     Ends a pending decision that can definitely never be recorded: the decision is canceled first, which fences the
///     delayed completion against late delivery, and only then is every gap plan use settled as canceled, including the
///     uses that were never acquired, so a delayed acquisition is refused. All effects use the deterministic command ids
///     the process driver would use, so a later driver step replays them. A decision that was already recorded recovers
///     forward. Nothing is inferred from missing native state.
/// </summary>
sealed class ReadinessDecisionFences(IRequestBus bus, IImmutableContentStore content)
{
    public async ValueTask<Result<ReceiverOutcome>> AbortAsync(ReadinessDecision decision, NativeFactReference source,
        ImmutableContentRef intentReference, string reason, Uuid? gapId, IExecutionContext context, CancellationToken ct)
    {
        var (program, intent) = (decision.Program!, decision.Intent!);
        var episode = intent.Header.Episode;
        var proof = await ReadinessContent.WriteDeterministicAsync(content, decision.TenantId, intent.Header.RootOperationId,
            ReadinessContent.FailureSchema, new ReadinessDecisionFailureProof(intent.ProgramId, intent.AssessmentId,
                reason, gapId, source, intent.Header.RootOperationId, decision.Generation, intentReference), ct).ConfigureAwait(false);
        var abortId = ReadinessEffects.DecisionReceiverCommandId(source.EventId, nameof(AbortReadinessDecision), null,
            episode);
        var aborted = await bus.SendAsync(new AbortReadinessDecision(abortId, intent.Header.RootOperationId,
            program.Stream, decision.Generation, 0, proof), context, ct).ConfigureAwait(false);
        if (!aborted.IsSuccess)
            return aborted;
        // A decision that was already recorded recovers forward: its own settlement releases the uses.
        if (aborted.Value is not (ReceiverOutcome.Applied or ReceiverOutcome.Replayed))
            return aborted;
        var canceled = aborted.Value switch
        {
            ReceiverOutcome.Applied applied => applied.Fact,
            ReceiverOutcome.Replayed replayed => replayed.Fact,
            _ => throw new InvalidOperationException("An abort that was not applied is handled above."),
        };
        var settled = await SettleCanceledAsync(decision, canceled, source, intentReference, context, ct)
            .ConfigureAwait(false);
        return settled.IsSuccess ? SourceUseReceiverSupport.Superseded(reason, canceled) : settled;
    }

    /// <summary>Settles every gap plan use of a canceled decision as canceled, in canonical key order.</summary>
    public async ValueTask<Result<ReceiverOutcome>> SettleCanceledAsync(ReadinessDecision decision,
        NativeFactReference canceled, NativeFactReference source, ImmutableContentRef intentReference,
        IExecutionContext context, CancellationToken ct)
    {
        var (program, intent) = (decision.Program!, decision.Intent!);
        var tenant = decision.TenantId;
        IReadOnlyList<SourceUseRequirement> uses;
        try
        {
            uses = await ImmutableSelectionManifests.ReadAsync<SourceUseRequirement>(content, tenant.ToString(),
                intent.RequiredPlanUses, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The frozen plan uses cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        IReadOnlyList<ReadinessGapView> gaps;
        try
        {
            gaps = await ImmutableSelectionManifests.ReadAsync<ReadinessGapView>(content, tenant.ToString(),
                intent.GapSelection, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The frozen gap set cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        foreach (var gap in gaps.OrderBy(item => ReadinessEffects.GapKey(tenant, intent.ProgramId, item.GapId),
                     Badger.Features.Kernel.Services.StreamKeyOrder.Instance))
        {
            var plan = new ReadinessGapPlan(tenant, intent.ProgramId, gap.GapId);
            if (uses.All(use => use.SourceOwner != plan.Stream))
                continue;
            var key = ReadinessEffects.GapKey(tenant, intent.ProgramId, gap.GapId);
            var settlementId = ReadinessEffects.DecisionReceiverCommandId(source.EventId,
                nameof(SettleReadinessGapPlanReadinessDecisionUse), key, intent.Header.Episode);
            var settled = await bus.SendAsync(new SettleReadinessGapPlanReadinessDecisionUse(settlementId, canceled,
                plan.Stream, intent.Header.RootOperationId, decision.Generation, null, intentReference, gap.GapId,
                intent.ProgramId, SourceUseSettlementDisposition.Canceled), context, ct).ConfigureAwait(false);
            if (!settled.IsSuccess)
                return settled;
        }

        return SourceUseReceiverSupport.Applied(canceled);
    }
}
