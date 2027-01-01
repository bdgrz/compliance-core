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
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.AccessReviews.Reactors;
/// <summary>
///     Starts <c>AccessReviewLaunchFanOut</c> from a committed launch. The process record, with the complete canonical
///     item list of the launch's intent manifest, exists before the source checkpoint advances; the sweep resumes it
///     if this reactor stops. A manifest that cannot be read yet is transient: no record is created from an
///     unverified launch.
/// </summary>
sealed partial class AccessReviewLaunchFanOutReactor(ProcessRootReaction process, IImmutableContentStore content, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<AccessReviewCampaignLaunched>
{
    public const string WorkloadName = "AccessReviewLaunchFanOutV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<AccessReviewCampaignLaunched> context, CancellationToken ct)
    {
        await AccessReviewReactorSources.VerifyAsync(sources, content, context, context.Trigger.Operation.Owner, ct)
            .ConfigureAwait(false);
        var launched = context.Trigger;
        AccessReviewItemIntentManifest manifest;
        try
        {
            manifest = await content.ReadJsonAsync<AccessReviewItemIntentManifest>(context.Source.Stream.Realm,
                launched.ItemIntentManifest, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The launch manifest cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        _ = await process.StartAsync(AccessReviewEffects.LaunchFanOutName, context, launched.ItemIntentManifest,
            manifest.Selections.Select(static selection => selection.ItemId.ToString()), $"reactor:{WorkloadName}", ct)
            .ConfigureAwait(false);
        return Result.Success;
    }
}
