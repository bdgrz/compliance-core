using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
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
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.Reactors;
/// <summary>
///     Settles every item use of a batch that ended: a published batch settles with <c>irreversible_decision</c>, which
///     makes the decisions visible, and a canceled batch settles with <c>canceled</c> after every item fence. Each
///     settlement is the deterministic effect of the terminal fact for that item, so a restarted reactor and the process
///     driver converge on the same command. A settlement is recorded even for an item whose use was never acquired, so a
///     delayed hold is refused.
/// </summary>
sealed partial class AccessReviewBulkSettlementReactor(IRequestBus bus,
    IImmutableContentStore content, IAggregateReader reader, AccessReviewManifests manifests, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<AccessReviewDecisionBatchPublished>,
        IReactorHandler<AccessReviewDecisionBatchCanceled>
{
    public const string WorkloadName = "AccessReviewBulkSettlementV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<AccessReviewDecisionBatchPublished> context, CancellationToken ct)
    {
        await AccessReviewReactorSources.VerifyAsync(sources, content, context, context.Trigger.Operation.Owner, ct)
            .ConfigureAwait(false);
        var reactionOutcome1 = await SettleAsync(context.Source.Stream.Realm, context.Trigger.Intent, SourceUseSettlementDisposition.IrreversibleDecision,
            context, ct).ConfigureAwait(false);
        if (!reactionOutcome1.IsSuccess)
            return reactionOutcome1;
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IReactorContext<AccessReviewDecisionBatchCanceled> context, CancellationToken ct)
    {
        await AccessReviewReactorSources.VerifyAsync(sources, content, context, context.Trigger.Operation.Owner, ct)
            .ConfigureAwait(false);
        var reactionOutcome1 = await SettleAsync(context.Source.Stream.Realm, context.Trigger.Intent, SourceUseSettlementDisposition.Canceled, context,
            ct).ConfigureAwait(false);
        if (!reactionOutcome1.IsSuccess)
            return reactionOutcome1;
        return Result.Success;
    }

    async ValueTask<Result> SettleAsync(string realm, ImmutableContentRef intentReference,
        SourceUseSettlementDisposition disposition, IExecutionContext context, CancellationToken ct)
    {
        var (tenant, intent, source) = await AccessReviewBulkReactions.ResolveAsync(realm, intentReference, content,
            reader, ct).ConfigureAwait(false);
        foreach (var selected in await AccessReviewBulkReactions.ItemsAsync(manifests, realm, intent, ct)
                     .ConfigureAwait(false))
        {
            var target = AccessReviewCompletionTarget.Of(tenant, intent.CampaignId, selected.ItemId).ToString();
            var settled = await bus.SendAsync(BulkAccessDecisionProcess.SettleCommand(source, intentReference, tenant,
                intent.CampaignId, intent.DecisionBatchId, selected.ItemId,
                BulkAccessDecisionProcess.ReceiverCommandId(source.EventId, nameof(SettleAccessReviewItemDecision),
                    target, intent.Header.Episode), disposition), context, ct).ConfigureAwait(false);
            if (!settled.IsSuccess)
                throw new ReactionCommandFailedException(settled.Error!);
        }

        return Result.Success;
    }
}
