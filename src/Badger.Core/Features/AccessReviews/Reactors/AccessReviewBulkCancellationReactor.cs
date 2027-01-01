using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.Reactors;
/// <summary>
///     Fences every selected item of a batch whose cancellation was accepted, including the items the batch never held,
///     before any hold is released. Each fence is the deterministic effect of the cancellation for that item, so a
///     restarted reactor converges on the same command. The items are fenced in canonical order; a fence that cannot
///     be applied yet is a transient failure, never a release.
/// </summary>
sealed partial class AccessReviewBulkCancellationReactor(IRequestBus bus,
    IImmutableContentStore content, IAggregateReader reader, AccessReviewManifests manifests, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<AccessReviewDecisionBatchCancellationAccepted>
{
    public const string WorkloadName = "AccessReviewBulkCancellationV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<AccessReviewDecisionBatchCancellationAccepted> context,
        CancellationToken ct)
    {
        await AccessReviewReactorSources.VerifyAsync(sources, content, context, context.Trigger.Operation.Owner, ct)
            .ConfigureAwait(false);
        var (tenant, intent, source) = await AccessReviewBulkReactions.ResolveAsync(context.Source.Stream.Realm,
            context.Trigger.Intent, content, reader, ct).ConfigureAwait(false);
        var items = await AccessReviewBulkReactions.ItemsAsync(manifests, context.Source.Stream.Realm, intent, ct)
            .ConfigureAwait(false);
        foreach (var selected in items)
        {
            var target = AccessReviewCompletionTarget.Of(tenant, intent.CampaignId, selected.ItemId).ToString();
            var command = new FenceAccessReviewItemDecision(
                BulkAccessDecisionProcess.ReceiverCommandId(source.EventId, nameof(FenceAccessReviewItemDecision),
                    target, intent.Header.Episode), source, selected.ItemOwner, intent.DecisionBatchId,
                AccessReviewEffects.Generation, null, context.Trigger.Intent, intent.CampaignId, selected.ItemId,
                intent.DecisionBatchId);
            var fenced = await bus.SendAsync(command, context, ct).ConfigureAwait(false);
            if (!fenced.IsSuccess)
                throw new ReactionCommandFailedException(fenced.Error!);
        }

        return Result.Success;
    }
}
