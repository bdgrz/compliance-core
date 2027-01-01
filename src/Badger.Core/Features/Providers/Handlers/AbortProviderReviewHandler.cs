using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Commands;
namespace Badger.Features.Providers.Handlers;

/// <summary>
///     Cancels the exact pending review after an authoritative permanent proof mismatch, before the irreversible
///     recording. The failure proof is verified content. A review that is already recorded recovers forward and the
///     receiver is a terminal no-op; an exact retry replays the original cancellation.
/// </summary>
sealed class AbortProviderReviewHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock) : IRequestHandler<AbortProviderReview, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<AbortProviderReview> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.OperationId == Uuid.Empty ||
            request.Generation != ProviderReviewEffects.Generation ||
            !Uuid.TryParse(request.Target.Realm, out var tenantId) || tenantId == Uuid.Empty ||
            request.Target != ProviderAssuranceStreams.Review(tenantId, request.OperationId))
            return SourceUseReceiverSupport.Permanent("The abort names another review, tenant or generation.");
        try
        {
            _ = await ProviderAssuranceContent.ReadAsync<ProviderReviewFailureProof>(content, tenantId,
                request.FailureProof, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return SourceUseReceiverSupport.Permanent($"The failure proof cannot be verified: {exception.Message}");
        }
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var owner = await reader.HydrateAsync(new ProviderAssuranceReview(tenantId, request.OperationId,
                    request.CommandId), ct).ConfigureAwait(false);
                if (owner.Requested is not { } requested)
                    return SourceUseReceiverSupport.Transient("The admitted review is not visible yet.");
                var header = await ProviderAssuranceContent.ReadAsync<ProviderReviewIntent>(content, tenantId,
                    requested.Intent, ct).ConfigureAwait(false);
                var provenance = SourceUseReceiverSupport.Child(request.CommandId, nameof(AbortProviderReview),
                    requested.Metadata.EventId, header.Header, owner.Stream, clock.GetUtcNow());
                var binding = AcceptedOperationBinding.Of(provenance);
                if (Decide(owner, binding) is { } early)
                    return early;
                var step = await executor.ExecuteAsync(new ProviderAssuranceReview(tenantId, request.OperationId,
                    request.CommandId), fresh =>
                {
                    if (Decide(fresh, binding) is { } decided)
                        return AggregateOutcome.Discard(Result<Decision>.Success(new Decision(decided)));
                    var raised = fresh.Cancel(provenance, request.FailureProof);
                    return raised.IsSuccess
                        ? AggregateOutcome.Commit(Result<Decision>.Success(new Decision(
                            SourceUseReceiverSupport.Applied(NativeFactReference.Of(fresh.Stream,
                                fresh.Acceptance.SelectedFact!)))))
                        : AggregateOutcome.Discard(Result<Decision>.Failure(raised.Error!));
                }, context, ct).ConfigureAwait(false);
                return step.IsSuccess ? step.Value!.Outcome : Result<ReceiverOutcome>.Failure(step.Error!);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The review changed concurrently; rehydrate and decide again.
            }
            catch (ImmutableContentIntegrityException exception)
            {
                return SourceUseReceiverSupport.Permanent($"The frozen review cannot be verified: {exception.Message}");
            }
        }
    }

    static Result<ReceiverOutcome>? Decide(ProviderAssuranceReview owner, AcceptedOperationBinding binding)
    {
        switch (owner.Acceptance.Decide(binding))
        {
            case NativeAcceptanceDecision.Replayed:
                return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(owner.Stream,
                    owner.Acceptance.SelectedFact!));
            case NativeAcceptanceDecision.Conflict:
                return Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError);
        }
        return owner.Recorded is { } recorded
            ? SourceUseReceiverSupport.Superseded("The review is already recorded; it recovers forward.",
                NativeFactReference.Of(owner.Stream, recorded))
            : default(Result<ReceiverOutcome>?);
    }

    sealed record Decision(Result<ReceiverOutcome> Outcome);
}
