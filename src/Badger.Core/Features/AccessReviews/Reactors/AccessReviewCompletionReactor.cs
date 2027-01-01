using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Events;
namespace Badger.Features.AccessReviews.Reactors;
/// <summary>
///     Starts <c>AccessReviewCampaignCompletionProcess</c> from a committed completion admission. The process record,
///     with the complete canonical target list of the drained item set, exists before the source checkpoint advances;
///     the sweep resumes it if this reactor stops. A set that cannot be read yet is transient.
/// </summary>
sealed partial class AccessReviewCompletionReactor(ProcessRootReaction process,
    IImmutableContentStore content, IAggregateReader reader, AccessReviewManifests manifests, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<AccessReviewCampaignCompletionAccepted>
{
    public const string WorkloadName = "AccessReviewCampaignCompletionV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<AccessReviewCampaignCompletionAccepted> context,
        CancellationToken ct)
    {
        await AccessReviewReactorSources.VerifyAsync(sources, content, context, context.Trigger.Operation.Owner, ct)
            .ConfigureAwait(false);
        var realm = context.Source.Stream.Realm;
        var tenant = Uuid.Parse(realm, CultureInfo.InvariantCulture);
        var campaignId = Uuid.Parse(context.Source.Stream.Resource, CultureInfo.InvariantCulture);
        IReadOnlyList<string> targets;
        try
        {
            var intent = await AccessReviewContent.ReadAsync<ClosureIntent>(content, tenant, context.Trigger.Intent, ct)
                .ConfigureAwait(false);
            var campaign = await reader.HydrateAsync(new AccessReviewCampaign(tenant, campaignId), ct)
                .ConfigureAwait(false);
            if (campaign.Launched is not { } launched)
                throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                    "The launch of the completing campaign is not visible yet.", true));
            targets = await manifests.CompletionTargetsAsync(tenant, campaignId, launched, intent, ct)
                .ConfigureAwait(false);
            if (targets.Count != intent.SourceUses.Count)
                throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                    "The pinned item set differs from the launched items.", false));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen completion cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        _ = await process.StartAsync(AccessReviewEffects.CompletionProcessName, context, context.Trigger.Intent, targets,
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
