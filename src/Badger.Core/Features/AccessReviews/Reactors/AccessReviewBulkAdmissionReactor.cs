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
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessReviews.Reactors;
/// <summary>
///     Starts <c>BulkAccessDecisionProcess</c> from a committed bulk decision admission. The process record, with the
///     complete canonical target list of the frozen selection, exists before the source checkpoint advances; the sweep
///     resumes it if this reactor stops. A selection that cannot be read yet is transient: no record is created from an
///     unverified admission.
/// </summary>
sealed partial class AccessReviewBulkAdmissionReactor(ProcessRootReaction process,
    IImmutableContentStore content, AccessReviewManifests manifests, ISourceFactResolver sources)
    : IReactor,
        IReactorHandler<AccessReviewDecisionBatchAdmitted>
{
    public const string WorkloadName = "AccessReviewDecisionBatchAdmissionV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<AccessReviewDecisionBatchAdmitted> context, CancellationToken ct)
    {
        await AccessReviewReactorSources.VerifyAsync(sources, content, context, context.Trigger.Operation.Owner, ct)
            .ConfigureAwait(false);
        var realm = context.Source.Stream.Realm;
        var tenant = Uuid.Parse(realm, CultureInfo.InvariantCulture);
        var campaignId = Uuid.Parse(context.Source.Stream.Resource, CultureInfo.InvariantCulture);
        IReadOnlyList<string> targets;
        try
        {
            var intent = await AccessReviewContent.ReadAsync<BulkAccessDecisionIntent>(content, tenant,
                context.Trigger.Intent, ct).ConfigureAwait(false);
            var items = await manifests.BulkItemsAsync(realm, intent.Items, ct).ConfigureAwait(false);
            if (items.Count != intent.Items.Count)
                throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                    "The frozen selection is not duplicate-free.", false));
            targets = [.. items.Values.Select(item => AccessReviewCompletionTarget.Of(tenant, campaignId, item.ItemId)
                .ToString())];
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen bulk decision cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        _ = await process.StartAsync(AccessReviewEffects.BulkProcessName, context, context.Trigger.Intent, targets,
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
