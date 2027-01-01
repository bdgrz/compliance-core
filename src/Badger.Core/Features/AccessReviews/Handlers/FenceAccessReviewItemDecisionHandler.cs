using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.AccessReviews.Rules;
using Badger.Features.AccessReviews.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>
///     Fences one item against a canceled batch before any hold is released: afterwards a delayed hold or apply of the
///     batch is refused, including on an item that was never held. The batch's accepted cancellation is found on the
///     authoritative batch; a cancellation that is not visible yet is transient and a batch that already published is a
///     terminal no-op (its decisions recover forward). An item fenced by an earlier delivery replays its fence.
/// </summary>
sealed class FenceAccessReviewItemDecisionHandler(IAggregateReader reader, IAggregateExecutor executor,
    AccessReviewBulkVerifier verifier, TimeProvider clock)
    : IRequestHandler<FenceAccessReviewItemDecision, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<FenceAccessReviewItemDecision> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty ||
            command.Generation != AccessReviewEffects.Generation || command.CampaignId == Uuid.Empty ||
            command.ItemId == Uuid.Empty || command.DecisionBatchId != command.OperationId ||
            !Uuid.TryParse(command.Target.Realm, CultureInfo.InvariantCulture, out var tenant) ||
            command.Target != AccessReviewEffects.ItemStream(tenant, command.CampaignId, command.ItemId))
            return SourceUseReceiverSupport.Permanent("The fence names another item stream, operation or generation.");
        var bulk = await verifier.ReadNativeAsync(tenant, command.CampaignId, command.Source, command.Intent,
            command.OperationId, ct).ConfigureAwait(false);
        if (bulk.Error is not null)
            return Result<ReceiverOutcome>.Failure(bulk.Error);
        var provenance = SourceUseReceiverSupport.Child(command.CommandId, nameof(FenceAccessReviewItemDecision),
            command.Source.EventId, AccessReviewIntentBindings.HeaderOf(bulk.Admitted!.Operation), command.Target,
            clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        var preparation = await NativeReceiverPreparation.PrepareAsync<AccessReviewItem, PreparedFence>(reader,
            () => Open(tenant, command), owner => Decide(owner, binding, command, provenance),
            (_, token) => PrepareAsync(tenant, command, bulk, token), ct).ConfigureAwait(false);
        if (!preparation.IsSuccess)
            return Result<ReceiverOutcome>.Failure(preparation.Error!);
        if (preparation.Value!.Outcome is { } known)
            return known;
        if (preparation.Value.Value!.Outcome is { } terminal)
            return terminal;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var current = await reader.HydrateAsync(Open(tenant, command), ct).ConfigureAwait(false);
                if (Decide(current, binding, command, provenance) is { } early)
                    return early;
                var step = await executor.ExecuteAsync(Open(tenant, command), item =>
                    {
                        if (Decide(item, binding, command, provenance) is { } decided)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(decided)));
                        var raised = item.FenceBulkDecision(provenance, command.Intent, command.Generation);
                        return raised.IsSuccess
                            ? AggregateOutcome.Commit(Result<Decided>.Success(new Decided(
                                SourceUseReceiverSupport.Applied(BulkReceiverSupport.Fact(item.Stream,
                                    item.Acceptance.SelectedFact!)))))
                            : AggregateOutcome.Discard(Result<Decided>.Failure(raised.Error!));
                    }, context, ct).ConfigureAwait(false);
                return step.IsSuccess ? step.Value!.Outcome : Result<ReceiverOutcome>.Failure(step.Error!);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The item changed concurrently; rehydrate and decide again.
            }
        }
    }

    async ValueTask<Result<PreparedFence>> PrepareAsync(Uuid tenant, FenceAccessReviewItemDecision command,
        AccessReviewBulk native, CancellationToken ct)
    {
        var bulk = await verifier.PrepareAsync(tenant, native, ct).ConfigureAwait(false);
        if (bulk.Error is not null)
            return Result<PreparedFence>.Failure(bulk.Error);
        try
        {
            if (await verifier.ItemOfAsync(command.Target.Realm, bulk.Intent!, command.Target.Resource, ct).ConfigureAwait(false)
                    is not { } selected || selected.ItemId != command.ItemId)
                return Result<PreparedFence>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The fence differs from the frozen bulk decision selection.", false));
            var batch = await reader.HydrateAsync(new AccessReviewDecisionBatch(tenant, command.CampaignId,
                command.DecisionBatchId), ct).ConfigureAwait(false);
            if (batch.Published is { } published)
                return Result<PreparedFence>.Success(new PreparedFence(SourceUseReceiverSupport.Superseded(
                    "The batch already published; its decisions recover forward.", BulkReceiverSupport.Fact(batch.Stream, published))));
            return batch.CancellationAccepted is null
                ? Result<PreparedFence>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The batch cancellation is not visible yet.", true))
                : Result<PreparedFence>.Success(new PreparedFence(null));
        }
        catch (ImmutableContentIntegrityException error)
        {
            ct.ThrowIfCancellationRequested();
            return Result<PreparedFence>.Failure(new RequestError(RequestErrorKind.Conflict,
                error.Message, error is ImmutableContentUnavailableException));
        }
    }

    static AccessReviewItem Open(Uuid tenant, FenceAccessReviewItemDecision command) =>
        new(tenant, command.CampaignId, command.ItemId, command.CommandId, command.DecisionBatchId);

    static Result<ReceiverOutcome>? Decide(AccessReviewItem item, AcceptedOperationBinding binding,
        FenceAccessReviewItemDecision command, OperationProvenance provenance)
    {
        var batchId = command.DecisionBatchId;
        if (item.FenceFor(batchId) is { } fenced &&
            (fenced.Intent != command.Intent || fenced.Operation.RootOperationId != command.OperationId ||
                fenced.Operation.CausationEventId != command.Source.EventId || fenced.Operation.FirstOwner != provenance.FirstOwner ||
                AcceptedOperationBinding.Of(fenced.Operation with { LogicalId = provenance.LogicalId }) != binding))
            return SourceUseReceiverSupport.Permanent("The fence has another exact native source binding.");
        if (BulkReceiverSupport.Decide(item.Acceptance, item.Stream, binding) is { } accepted)
            return accepted;
        return item.FenceFor(batchId) is { } fence
            ? SourceUseReceiverSupport.Replayed(BulkReceiverSupport.Fact(item.Stream, fence))
            : default(Result<ReceiverOutcome>?);
    }

    sealed record PreparedFence(Result<ReceiverOutcome>? Outcome);

    sealed record Decided(Result<ReceiverOutcome> Outcome);
}
