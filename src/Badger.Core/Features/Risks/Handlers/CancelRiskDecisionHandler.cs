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
///     Cancels the pending residual assessment or acceptance when a fact it relies on changed first. A decision that is
///     already recorded recovers forward; an exact retry replays the cancellation.
/// </summary>
sealed class CancelRiskDecisionHandler(IAggregateExecutor executor, RiskDecisionVerifier verifier, TimeProvider clock)
    : IRequestHandler<CancelRiskDecision, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<CancelRiskDecision> context,
        CancellationToken ct)
    {
        var request = context.Request;
        for (var attempt = 1; ; attempt++)
        {
            var loaded = await verifier.LoadAsync(request.Source, request.Intent, request.RiskId, request.OperationId, false,
                ct).ConfigureAwait(false);
            if (loaded.Error is not null)
                return Result<ReceiverOutcome>.Failure(loaded.Error);
            var (owner, decision) = (loaded.Owner!, loaded.Decision!);
            if (request.Target != owner.Stream)
                return SourceUseReceiverSupport.Permanent("The cancellation names another risk evaluation.");
            if (Ended(owner, decision) is { } early)
                return early;
            var provenance = SourceUseReceiverSupport.Child(request.CommandId, nameof(CancelRiskDecision),
                request.Source.EventId, loaded.Intent!.Header, owner.Stream, clock.GetUtcNow());
            try
            {
                return await executor.ExecuteAsync(new RiskEvaluation(owner.TenantId, owner.Id, request.CommandId,
                    request.OperationId), fresh =>
                {
                    if (Ended(fresh, fresh.SelectedDecision!) is { } ended)
                        return AggregateOutcome.Discard(ended);
                    var canceled = fresh.CancelDecision(provenance, request.Reason);
                    return canceled.IsSuccess
                        ? AggregateOutcome.Commit(SourceUseReceiverSupport.Applied(NativeFactReference.Of(fresh.Stream,
                            fresh.Acceptance.SelectedFact!)))
                        : AggregateOutcome.Discard(Result<ReceiverOutcome>.Failure(canceled.Error!));
                }, context, ct).ConfigureAwait(false);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The evaluation changed concurrently; load and decide again.
            }
        }
    }

    static Result<ReceiverOutcome>? Ended(RiskEvaluation owner, RiskDecision decision)
    {
        if (decision.Outcome is not { } outcome)
            return null;
        var fact = NativeFactReference.Of(owner.Stream, outcome);
        return decision.Canceled is null
            ? SourceUseReceiverSupport.Superseded("The risk decision is already recorded; it recovers forward.", fact)
            : SourceUseReceiverSupport.Replayed(fact);
    }
}
