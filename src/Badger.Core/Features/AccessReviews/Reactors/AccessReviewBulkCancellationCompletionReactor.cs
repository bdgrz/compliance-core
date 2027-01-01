using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.AccessReviews.Reactors;
/// <summary>
///     Completes the cancellation of a batch once every selected item carries its fence. The complete fence proof set is
///     read from the item streams; an item whose fence is not visible yet is a transient failure, so the batch is never
///     reported canceled while a delayed hold or apply could still land.
/// </summary>
sealed partial class AccessReviewBulkCancellationCompletionReactor(IRequestBus bus, IImmutableContentStore content, IAggregateReader reader, AccessReviewManifests manifests, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<AccessReviewDecisionBatchCancellationAccepted>
{
    public const string WorkloadName = "AccessReviewBulkCancellationCompletionV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<AccessReviewDecisionBatchCancellationAccepted> context,
        CancellationToken ct)
    {
        await AccessReviewReactorSources.VerifyAsync(sources, content, context, context.Trigger.Operation.Owner, ct)
            .ConfigureAwait(false);
        var realm = context.Source.Stream.Realm;
        var (tenant, intent, source) = await AccessReviewBulkReactions.ResolveAsync(realm, context.Trigger.Intent,
            content, reader, ct).ConfigureAwait(false);
        var items = await AccessReviewBulkReactions.ItemsAsync(manifests, realm, intent, ct).ConfigureAwait(false);
        var proofs = new List<BulkItemFenceProof>(items.Count);
        foreach (var selected in items)
        {
            var item = await reader.HydrateAsync(new AccessReviewItem(tenant, intent.CampaignId, selected.ItemId, selectedBatchId: intent.DecisionBatchId), ct)
                .ConfigureAwait(false);
            if (item.FenceFor(intent.DecisionBatchId) is not { } fence)
                throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                    $"The fence of item {selected.ItemId} is not visible yet.", true));
            proofs.Add(new BulkItemFenceProof(selected.ItemId, NativeFactReference.Of(item.Stream, fence)));
        }

        var commandId = BulkAccessDecisionProcess.ReceiverCommandId(source.EventId,
            nameof(CompleteAccessReviewDecisionBatchCancellation), null, intent.Header.Episode);
        var proofSet = await content.WriteJsonAsync<IReadOnlyList<BulkItemFenceProof>>(realm,
            Uuid.CreateVersion5(commandId, "item-fence-proofs"), BulkItemFenceProof.Schema, proofs, ct)
            .ConfigureAwait(false);
        var completed = await bus.SendAsync(new CompleteAccessReviewDecisionBatchCancellation(commandId, source,
            context.Source.Stream, intent.DecisionBatchId, AccessReviewEffects.Generation, null, context.Trigger.Intent,
            intent.DecisionBatchId, proofSet), context, ct).ConfigureAwait(false);
        if (!completed.IsSuccess)
            throw new ReactionCommandFailedException(completed.Error!);
        return Result.Success;
    }
}
