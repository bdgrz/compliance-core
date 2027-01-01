using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.AccessReviews.Rules;
using Badger.Features.AccessReviews.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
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
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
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
using Badger.Features.Content.Persistence;
using Badger.Features.SourceUse.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>
///     Publishes every provisional decision of the batch as one fact. The proof set the command presents is only a
///     claim: the receiver hydrates every selected item in canonical order and finds its exact hold and its exact
///     provisional decision (event and position), and refuses a partial, changed or fenced set. A provisional decision
///     that is not visible yet is transient and a mismatch is permanent. The terminal result is the complete list of
///     decisions the batch made. A canceled batch is a terminal no-op.
/// </summary>
sealed class PublishAccessReviewDecisionBatchHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, AccessReviewBulkVerifier verifier, AccessReviewManifests manifests,
    TimeProvider clock) : IRequestHandler<PublishAccessReviewDecisionBatch, ReceiverOutcome>
{
    const int MaximumAttempts = 4;

    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<PublishAccessReviewDecisionBatch> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.OperationId == Uuid.Empty ||
            command.Generation != AccessReviewEffects.Generation || command.DecisionBatchId != command.OperationId ||
            command.ExpectedRevision is not null ||
            !Uuid.TryParse(command.Target.Realm, CultureInfo.InvariantCulture, out var tenant))
            return SourceUseReceiverSupport.Permanent("The publication names another batch stream, operation or generation.");
        if (!Uuid.TryParse(command.Source.Stream.Resource, CultureInfo.InvariantCulture, out var campaignId))
            return SourceUseReceiverSupport.Permanent("The source is not an admitted bulk decision of a campaign.");
        var bulk = await verifier.ReadNativeAsync(tenant, campaignId, command.Source, command.Intent, command.OperationId, ct)
            .ConfigureAwait(false);
        if (bulk.Error is not null)
            return Result<ReceiverOutcome>.Failure(bulk.Error);
        if (command.Target != AccessReviewEffects.BatchStream(tenant, campaignId, command.DecisionBatchId))
            return SourceUseReceiverSupport.Permanent("The publication names another batch stream.");

        var provenance = SourceUseReceiverSupport.Child(command.CommandId, nameof(PublishAccessReviewDecisionBatch),
            command.Source.EventId, AccessReviewIntentBindings.HeaderOf(bulk.Admitted!.Operation), command.Target, clock.GetUtcNow());
        var binding = AcceptedOperationBinding.Of(provenance);
        var preparation = await NativeReceiverPreparation.PrepareAsync<AccessReviewDecisionBatch, PreparedPublication>(reader,
            () => new AccessReviewDecisionBatch(tenant, campaignId, command.DecisionBatchId, command.CommandId),
            owner => Decide(owner, binding, command, provenance),
            (owner, token) => PrepareAsync(tenant, campaignId, command, bulk, owner, token), ct).ConfigureAwait(false);
        if (!preparation.IsSuccess)
            return Result<ReceiverOutcome>.Failure(preparation.Error!);
        if (preparation.Value!.Outcome is { } known)
            return known;
        var prepared = preparation.Value.Value!;
        if (prepared.Outcome is { } terminal)
            return terminal;
        var result = prepared.Content!;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var step = await executor.ExecuteAsync(new AccessReviewDecisionBatch(tenant, campaignId,
                    command.DecisionBatchId, command.CommandId), fresh =>
                    {
                        if (Decide(fresh, binding, command, provenance) is { } decided)
                            return AggregateOutcome.Discard(Result<Decided>.Success(new Decided(decided)));
                        var raised = fresh.Publish(provenance, command.ItemDecisionProofs, result);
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
                // The batch changed concurrently; rehydrate and decide again, including against a cancellation.
            }
        }
    }

    async ValueTask<Result<PreparedPublication>> PrepareAsync(Uuid tenant, Uuid campaignId,
        PublishAccessReviewDecisionBatch command, AccessReviewBulk native, AccessReviewDecisionBatch batch, CancellationToken ct)
    {
        var bulk = await verifier.PrepareAsync(tenant, native, ct).ConfigureAwait(false);
        if (bulk.Error is not null)
            return Result<PreparedPublication>.Failure(bulk.Error);
        if (batch.Accepted is null)
            return Result<PreparedPublication>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The batch is not materialized yet.", true));
        try
        {
            var verified = await VerifyProofsAsync(tenant, campaignId, command, bulk.Intent!, ct).ConfigureAwait(false);
            if (verified.Outcome is { } outcome)
                return outcome.IsSuccess
                    ? Result<PreparedPublication>.Success(new PreparedPublication(null, outcome))
                    : Result<PreparedPublication>.Failure(outcome.Error!);
            var body = await content.WriteJsonAsync(command.Target.Realm, Uuid.CreateVersion5(command.CommandId, "result-body"),
                AccessReviewContent.BulkResultSchema, new BulkAccessDecisionResult(verified.Decisions!), ct)
                .ConfigureAwait(false);
            var result = await content.WriteJsonAsync(command.Target.Realm, Uuid.CreateVersion5(command.CommandId, "result"),
                "mutation-result-content.v1", new MutationResultContent(AccessReviewContent.BulkResultSchema,
                    new StandardResponseBody(body)), ct).ConfigureAwait(false);
            return Result<PreparedPublication>.Success(new PreparedPublication(result, null));
        }
        catch (ImmutableContentIntegrityException error)
        {
            ct.ThrowIfCancellationRequested();
            return Result<PreparedPublication>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The frozen bulk decision cannot be verified yet: {error.Message}", error is ImmutableContentUnavailableException));
        }
    }

    async Task<Verified> VerifyProofsAsync(Uuid tenant, Uuid campaignId, PublishAccessReviewDecisionBatch command,
        BulkAccessDecisionIntent intent, CancellationToken ct)
    {
        var proofs = await AccessReviewContent.ReadAsync<IReadOnlyList<BulkItemDecisionProof>>(content, tenant,
            command.ItemDecisionProofs, ct).ConfigureAwait(false);
        var items = await manifests.BulkItemsAsync(command.Target.Realm, intent.Items, ct).ConfigureAwait(false);
        if (proofs.Count != items.Count || intent.Items.Count != items.Count)
            return Verified.Fail(SourceUseReceiverSupport.Permanent("The proof set is not the complete selection."));
        if (proofs.Select(static proof => proof.ItemId).Distinct().Count() != proofs.Count)
            return Verified.Fail(SourceUseReceiverSupport.Permanent("The proof set repeats an item."));
        var byItem = proofs.ToDictionary(static proof => proof.ItemId);
        var decisions = new List<AccessDecisionView>(items.Count);
        foreach (var (resource, selected) in items.OrderBy(static pair => pair.Key, Badger.Features.Kernel.Services.StreamKeyOrder.Instance))
        {
            if (!byItem.TryGetValue(selected.ItemId, out var proof))
                return Verified.Fail(SourceUseReceiverSupport.Permanent("The proof set omits a selected item."));
            var item = await reader.HydrateAsync(new AccessReviewItem(tenant, campaignId, selected.ItemId, selectedBatchId: command.DecisionBatchId).ForSourceUse(candidate => candidate.BulkKey(command.DecisionBatchId)), ct)
                .ConfigureAwait(false);
            if (item.ItemId != selected.ItemId || item.Stream.Resource != resource)
                return Verified.Fail(SourceUseReceiverSupport.Permanent("The proof set names another item."));
            if (item.IsFenced(command.DecisionBatchId))
                return Verified.Fail(SourceUseReceiverSupport.Superseded("An item was fenced against the canceled batch.",
                    BulkReceiverSupport.Fact(item.Stream, item.FenceFor(command.DecisionBatchId)!)));
            var key = item.BulkKey(command.DecisionBatchId);
            if (item.ProvisionalFor(command.DecisionBatchId) is not { } provisional ||
                item.Uses.GrantOf(key) is not { } hold || item.Uses.Find(key) is not { IsActive: true })
                return Verified.Fail(SourceUseReceiverSupport.Transient(
                    $"The hold and provisional decision of item {selected.ItemId} are not visible yet."));
            if (proof.Decision != BulkReceiverSupport.Fact(item.Stream, provisional) || proof.Hold != hold.GrantEvent)
                return Verified.Fail(SourceUseReceiverSupport.Permanent(
                    $"The proof of item {selected.ItemId} differs from its applied decision."));
            var applied = await AccessReviewContent.ReadAsync<IReadOnlyList<AccessDecisionView>>(content, tenant,
                provisional.DecisionsManifest, ct).ConfigureAwait(false);
            decisions.AddRange(applied);
        }

        return new Verified(null, decisions);
    }

    static Result<ReceiverOutcome>? Decide(AccessReviewDecisionBatch batch, AcceptedOperationBinding binding,
        PublishAccessReviewDecisionBatch command, OperationProvenance provenance)
    {
        if (batch.Accepted is { } materialized &&
            (materialized.Intent != command.Intent || materialized.Operation.RootOperationId != command.OperationId ||
                materialized.Operation.CausationEventId != command.Source.EventId || materialized.Operation.FirstOwner != provenance.FirstOwner))
            return SourceUseReceiverSupport.Permanent("The materialized batch has another exact native admission.");
        if (batch.Published is { } prior &&
            (prior.Intent != command.Intent || prior.Operation.RootOperationId != command.OperationId ||
                prior.Operation.CausationEventId != command.Source.EventId || prior.Operation.FirstOwner != provenance.FirstOwner ||
                AcceptedOperationBinding.Of(prior.Operation with { LogicalId = provenance.LogicalId }) != binding))
            return SourceUseReceiverSupport.Permanent("The published batch has another exact native source binding.");
        // Publication is irreversible. As before, its accepted retry returns the recorded proof set and result.
        // A new publication must verify the incoming proof claim in PrepareAsync.
        if (BulkReceiverSupport.Decide(batch.Acceptance, batch.Stream, binding) is { } accepted)
            return accepted;
        if (batch.Published is { } published)
            return SourceUseReceiverSupport.Replayed(BulkReceiverSupport.Fact(batch.Stream, published));
        return batch.CancellationAccepted is { } canceled
            ? SourceUseReceiverSupport.Superseded("The bulk decision was canceled; nothing is published.",
                BulkReceiverSupport.Fact(batch.Stream, canceled))
            : default(Result<ReceiverOutcome>?);
    }

    sealed record PreparedPublication(ImmutableContentRef? Content, Result<ReceiverOutcome>? Outcome);

    sealed record Verified(Result<ReceiverOutcome>? Outcome, IReadOnlyList<AccessDecisionView>? Decisions)
    {
        public static Verified Fail(Result<ReceiverOutcome> outcome) => new(outcome, null);
    }

    sealed record Decided(Result<ReceiverOutcome> Outcome);
}
