using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Processes;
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
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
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
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.Reactors;
/// <summary>
///     Settles every item use of a canceled completion. The cancellation is committed first, so a delayed acquisition
///     always meets the fence before any use is cleared; each settlement is the deterministic effect of the process
///     for that item, so a restarted reactor and the process driver converge on the same command. A settlement is
///     recorded even for an item whose use was never acquired, so a delayed acquisition is refused. A process record
///     that is not visible yet is a transient failure, never a release.
/// </summary>
sealed partial class AccessReviewCompletionSettlementReactor(IRequestBus bus,
    IProcessRecordStore records, IAggregateReader reader, ISourceFactResolver sources, IImmutableContentStore content)
    : IReactor,
        IReactorHandler<AccessReviewCampaignCompletionCanceled>
{
    public const string WorkloadName = "AccessReviewCompletionSettlementV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<AccessReviewCampaignCompletionCanceled> context,
        CancellationToken ct)
    {
        await AccessReviewReactorSources.VerifyAsync(sources, content, context, context.Trigger.Operation.Owner, ct)
            .ConfigureAwait(false);
        var tenant = Uuid.Parse(context.Source.Stream.Realm, System.Globalization.CultureInfo.InvariantCulture);
        var campaignId = Uuid.Parse(context.Source.Stream.Resource, System.Globalization.CultureInfo.InvariantCulture);
        var campaign = await reader.HydrateAsync(new AccessReviewCampaign(tenant, campaignId, selectedRootId: context.Trigger.Operation.RootOperationId), ct).ConfigureAwait(false);
        var accepted = campaign.AcceptedFor(context.Trigger.Operation.RootOperationId);
        if (accepted is null)
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                "The accepted completion root is not visible yet.", true));
        var key = ProcessKey.ForRoot(AccessReviewEffects.CompletionProcessName,
            context.Trigger.Operation.RootOperationId, NativeFactReference.Of(context.Source.Stream, accepted));
        var record = await records.ReadAsync(key, ct).ConfigureAwait(false);
        if (record is null)
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                "The completion process record is not visible yet.", true));
        foreach (var target in record.Targets)
        {
            var settled = await bus.SendAsync(AccessReviewCompletionProcess.SettleCommand(record, target,
                AccessReviewCompletionProcess.ReceiverCommandId(record.Source.EventId,
                    nameof(SettleAccessReviewItemCampaignCompletionUse), target, record.Episode),
                SourceUseSettlementDisposition.Canceled), context, ct).ConfigureAwait(false);
            if (!settled.IsSuccess)
                throw new ReactionCommandFailedException(settled.Error!);
        }

        return Result.Success;
    }
}
