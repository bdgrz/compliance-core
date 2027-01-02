using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Risks.Readers;
using Badger.Features.Risks.Services;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Processes;
using Badger.Features.Risks.Rules;
using Badger.Features.SourceUse.Processes;
namespace Badger.Features.Risks.Handlers;

/// <summary>
///     Records the pending residual assessment or acceptance on the risk evaluation once the risk method, the risk
///     governance and the accepted control treatment it relies on are each held by their owner. The facts cannot change
///     while they are held, so the change computed at admission is still the correct one. An exact retry replays the
///     recorded fact.
/// </summary>
sealed class CompleteRiskDecisionHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, RiskEvaluationReader evaluations, RiskDecisionVerifier verifier)
    : IRequestHandler<CompleteRiskDecision, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<CompleteRiskDecision> context,
        CancellationToken ct)
    {
        var request = context.Request;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await CompleteAsync(request, context, ct).ConfigureAwait(false);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The evaluation changed concurrently; load and decide again.
            }
            catch (ImmutableContentIntegrityException exception)
            {
                return Result<ReceiverOutcome>.Failure(RiskEvaluationReadFailure.Of(exception));
            }
        }
    }

    async ValueTask<Result<ReceiverOutcome>> CompleteAsync(CompleteRiskDecision request, IExecutionContext context,
        CancellationToken ct)
    {
        var loaded = await verifier.LoadAsync(request.Source, request.Intent, request.RiskId, request.OperationId, false, ct)
            .ConfigureAwait(false);
        if (loaded.Error is not null)
            return Result<ReceiverOutcome>.Failure(loaded.Error);
        var (owner, decision, intent) = (loaded.Owner!, loaded.Decision!, loaded.Intent!);
        if (request.Target != owner.Stream)
            return SourceUseReceiverSupport.Permanent("The completion names another risk evaluation.");
        if (decision.Canceled is { } canceled)
            return Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected("The risk decision was canceled.",
                NativeFactReference.Of(owner.Stream, canceled)));
        if (decision.Outcome is { } recorded)
            return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(owner.Stream, recorded));
        foreach (var requirement in loaded.Requirements!)
            if (!await IsHeldAsync(intent, owner, request.OperationId, requirement, ct).ConfigureAwait(false))
                return SourceUseReceiverSupport.Transient("A fact the risk decision relies on is not held yet.");

        var snapshot = await evaluations.ReadAsync(owner, intent.ProgramId, ct).ConfigureAwait(false);
        var before = snapshot.ToView();
        snapshot.Rules.RaiseEvent(intent.Mutation());
        var frozen = await RiskEvaluationContent.FreezeAsync(content, before, snapshot.Rules, nameof(CompleteRiskDecision), ct)
            .ConfigureAwait(false);
        var (_, result) = intent.Assessment is { } assessment
            ? await NativeContent.FreezeAsync(content, owner.TenantId, RiskEvaluationContent.AssessmentResultSchema,
                assessment.Assessment, ct).ConfigureAwait(false)
            : await NativeContent.FreezeAsync(content, owner.TenantId, RiskEvaluationContent.AcceptanceResultSchema,
                intent.Acceptance!.Acceptance, ct).ConfigureAwait(false);
        // The decision keeps its admission time, so a trigger raised after it stays open.
        var provenance = SourceUseReceiverSupport.Child(request.CommandId, nameof(CompleteRiskDecision), request.Source.EventId,
            intent.Header, owner.Stream, intent.Header.AcceptedAt);
        var (sequence, position) = (owner.NativeSequence, owner.CommittedStreamPosition);
        return await executor.ExecuteAsync(new RiskEvaluation(owner.TenantId, owner.Id, request.CommandId), fresh =>
        {
            var appended = fresh.Append(RiskEvaluationContent.Fact(frozen, sequence + 1, provenance, null, result), frozen,
                sequence, position);
            return appended.IsSuccess
                ? AggregateOutcome.Commit(SourceUseReceiverSupport.Applied(NativeFactReference.Of(fresh.Stream,
                    fresh.Acceptance.SelectedFact!)))
                : AggregateOutcome.Discard(Result<ReceiverOutcome>.Failure(appended.Error!));
        }, context, ct).ConfigureAwait(false);
    }

    async ValueTask<bool> IsHeldAsync(RiskDecisionIntent intent, RiskEvaluation evaluation, Uuid decisionId,
        SourceUseRequirement requirement, CancellationToken ct)
    {
        var key = RiskDecisionEffects.UseKey(decisionId, evaluation.Stream, requirement.SourceOwner);
        var tenant = evaluation.TenantId;
        var uses = requirement.SourceOwner.Area switch
        {
            RiskMethod.Area => (await reader.HydrateAsync(new RiskMethod(tenant, intent.ProgramId).ForSourceUses(key), ct)
                .ConfigureAwait(false)).Uses,
            RiskGovernance.Area => (await reader.HydrateAsync(new RiskGovernance(tenant, intent.ProgramId, intent.RiskId)
                .ForSourceUses(key), ct).ConfigureAwait(false)).Uses,
            _ => (await reader.HydrateAsync(new RiskTreatmentAssertion(tenant, intent.ProgramId, intent.RiskId,
                intent.ControlId ?? Uuid.Empty).ForSourceUses(key), ct).ConfigureAwait(false)).Uses,
        };
        return uses.Find(key) is { IsActive: true };
    }
}
