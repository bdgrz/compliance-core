using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.AccessReviews.Rules;
using Badger.Features.AccessReviews.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>
///     Completes the accepted cancellation once every selected item carries its fence. The fence set the command
///     presents is only a claim: the receiver hydrates every item and finds its exact fence fact, so a cancellation
///     cannot complete while a delayed hold or apply could still land. A fence that is not visible yet is transient and
///     a mismatch is permanent. A batch that already published is a terminal no-op.
/// </summary>
sealed class CompleteAccessReviewDecisionBatchCancellationHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, AccessReviewBulkVerifier verifier, AccessReviewManifests manifests,
    TimeProvider clock) : IRequestHandler<CompleteAccessReviewDecisionBatchCancellation, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<CompleteAccessReviewDecisionBatchCancellation> context, CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty ||
            command.Generation != AccessReviewEffects.Generation || command.DecisionBatchId != command.OperationId ||
            !Uuid.TryParse(command.Target.Realm, CultureInfo.InvariantCulture, out var tenant) ||
            !Uuid.TryParse(command.Source.Stream.Resource, CultureInfo.InvariantCulture, out var campaignId) ||
            command.Target != AccessReviewEffects.BatchStream(tenant, campaignId, command.DecisionBatchId))
            return SourceUseReceiverSupport.Permanent(
                "The completion names another batch stream, operation or generation.");
        var bulk = await verifier.ReadNativeAsync(tenant, campaignId, command.Source, command.Intent, command.OperationId, ct)
            .ConfigureAwait(false);
        if (bulk.Error is not null)
            return Result<ReceiverOutcome>.Failure(bulk.Error);
        var provenance = SourceUseReceiverSupport.Child(command.CommandId,
            nameof(CompleteAccessReviewDecisionBatchCancellation), command.Source.EventId,
            AccessReviewIntentBindings.HeaderOf(bulk.Admitted!.Operation), command.Target,
            clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        var preparation = await NativeReceiverPreparation.PrepareAsync<AccessReviewDecisionBatch, VerifiedCancellation>(reader,
            () => new AccessReviewDecisionBatch(tenant, campaignId, command.DecisionBatchId, command.CommandId),
            owner => Decide(owner, binding, command, provenance),
            (owner, token) => PrepareAsync(tenant, campaignId, command, bulk, owner, token), ct).ConfigureAwait(false);
        if (!preparation.IsSuccess)
            return Result<ReceiverOutcome>.Failure(preparation.Error!);
        if (preparation.Value!.Outcome is { } known)
            return known;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var step = await executor.ExecuteAsync(new AccessReviewDecisionBatch(tenant, campaignId,
                    command.DecisionBatchId, command.CommandId), fresh =>
                    {
                        if (Decide(fresh, binding, command, provenance) is { } decided)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(decided)));
                        var raised = fresh.CompleteCancellation(provenance, command.ItemFenceProofs);
                        return raised.IsSuccess
                            ? AggregateOutcome.Commit(Result<Decided>.Success(new Decided(
                                SourceUseReceiverSupport.Applied(BulkReceiverSupport.Fact(fresh.Stream,
                                    fresh.Acceptance.SelectedFact!)))))
                            : AggregateOutcome.Discard(Result<Decided>.Failure(raised.Error!));
                    }, context, ct).ConfigureAwait(false);
                return step.IsSuccess ? step.Value!.Outcome : Result<ReceiverOutcome>.Failure(step.Error!);
            }
            catch (EventStreamConcurrencyException) when (attempt < MaximumAttempts)
            {
                // The batch changed concurrently; rehydrate and decide again.
            }
        }
    }

    async ValueTask<Result<VerifiedCancellation>> PrepareAsync(Uuid tenant, Uuid campaignId,
        CompleteAccessReviewDecisionBatchCancellation command, AccessReviewBulk native, AccessReviewDecisionBatch batch,
        CancellationToken ct)
    {
        var bulk = await verifier.PrepareAsync(tenant, native, ct).ConfigureAwait(false);
        if (bulk.Error is not null)
            return Result<VerifiedCancellation>.Failure(bulk.Error);
        if (batch.CancellationAccepted is null)
            return Result<VerifiedCancellation>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The batch cancellation is not visible yet.", true));
        try
        {
            if (await VerifyFencesAsync(tenant, campaignId, command, bulk.Intent!, ct).ConfigureAwait(false) is { } failure)
                return Result<VerifiedCancellation>.Failure(failure.Error!);
            return Result<VerifiedCancellation>.Success(new VerifiedCancellation());
        }
        catch (ImmutableContentIntegrityException error)
        {
            ct.ThrowIfCancellationRequested();
            return Result<VerifiedCancellation>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The frozen bulk decision cannot be verified yet: {error.Message}", error is ImmutableContentUnavailableException));
        }
    }

    async Task<Result<ReceiverOutcome>?> VerifyFencesAsync(Uuid tenant, Uuid campaignId,
        CompleteAccessReviewDecisionBatchCancellation command, BulkAccessDecisionIntent intent, CancellationToken ct)
    {
        var proofs = await AccessReviewContent.ReadAsync<IReadOnlyList<BulkItemFenceProof>>(content, tenant,
            command.ItemFenceProofs, ct).ConfigureAwait(false);
        var items = await manifests.BulkItemsAsync(command.Target.Realm, intent.Items, ct).ConfigureAwait(false);
        if (proofs.Count != items.Count)
            return SourceUseReceiverSupport.Permanent("The fence set is not the complete selection.");
        if (proofs.Select(static proof => proof.ItemId).Distinct().Count() != proofs.Count)
            return SourceUseReceiverSupport.Permanent("The fence set repeats an item.");
        var byItem = proofs.ToDictionary(static proof => proof.ItemId);
        foreach (var selected in items.Values)
        {
            if (!byItem.TryGetValue(selected.ItemId, out var proof))
                return SourceUseReceiverSupport.Permanent("The fence set omits a selected item.");
            var item = await reader.HydrateAsync(new AccessReviewItem(tenant, campaignId, selected.ItemId, selectedBatchId: intent.DecisionBatchId), ct)
                .ConfigureAwait(false);
            if (item.FenceFor(command.DecisionBatchId) is not { } fence)
                return SourceUseReceiverSupport.Transient($"The fence of item {selected.ItemId} is not visible yet.");
            if (proof.Fence != BulkReceiverSupport.Fact(item.Stream, fence))
                return SourceUseReceiverSupport.Permanent($"The fence proof of item {selected.ItemId} differs from its fence.");
        }

        return null;
    }

    static Result<ReceiverOutcome>? Decide(AccessReviewDecisionBatch batch, AcceptedOperationBinding binding,
        CompleteAccessReviewDecisionBatchCancellation command, OperationProvenance provenance)
    {
        if (batch.Accepted is { } materialized &&
            (materialized.Intent != command.Intent || materialized.Operation.RootOperationId != command.OperationId ||
                materialized.Operation.CausationEventId != command.Source.EventId || materialized.Operation.FirstOwner != provenance.FirstOwner))
            return SourceUseReceiverSupport.Permanent("The materialized batch has another exact native admission.");
        if (batch.Canceled is { } prior &&
            (prior.Intent != command.Intent || prior.Operation.RootOperationId != command.OperationId ||
                prior.Operation.CausationEventId != command.Source.EventId || prior.Operation.FirstOwner != provenance.FirstOwner ||
                AcceptedOperationBinding.Of(prior.Operation with { LogicalId = provenance.LogicalId }) != binding))
            return SourceUseReceiverSupport.Permanent("The canceled batch has another exact native source binding.");
        // As before, an accepted cancellation retry returns its recorded fence set; only a new one verifies the claim.
        if (BulkReceiverSupport.Decide(batch.Acceptance, batch.Stream, binding) is { } accepted)
            return accepted;
        if (batch.Canceled is { } canceled)
            return SourceUseReceiverSupport.Replayed(BulkReceiverSupport.Fact(batch.Stream, canceled));
        return batch.Published is { } published
            ? SourceUseReceiverSupport.Superseded("The batch already published; its decisions recover forward.",
                BulkReceiverSupport.Fact(batch.Stream, published))
            : default(Result<ReceiverOutcome>?);
    }

    sealed record VerifiedCancellation;

    sealed record Decided(Result<ReceiverOutcome> Outcome);
}
