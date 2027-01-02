using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Readers;
using Badger.Features.Operations.Models;
using Badger.Features.Work.Services;
namespace Badger.Features.Work.Authorizers;

/// <summary>Reauthorizes an original receipt through current identities and source restrictions, never cached decisions.</summary>
public sealed class WorkAssignmentAuthorization(WorkQueueReader queue, AccessReviewReader reviews,
    PolicyAcknowledgementRecorderGuard acknowledgements)
{
    internal async ValueTask<Result> AuthorizeAsync(Uuid tenantId, Uuid programId, OperationsActor actor,
        WorkAssignmentSourceIdentity source, string commandKind, CancellationToken ct)
    {
        if (source.TenantId != tenantId || source.ProgramId != programId || source.WorkItemId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The captured work source differs from this exact request scope."));
        var candidate = source.Describe();
        if (AccessReviewCampaignWork.IsReview(source.Kind) || AccessReviewCampaignWork.IsRemediation(source.Kind))
        {
            if (source.AccessReviewCampaignId is not { } campaignId)
                return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The captured access-review work has no authoritative campaign identity."));
            var campaign = await reviews.ReadCampaignIdentityAsync(tenantId, campaignId, Uuid.Empty, ct).ConfigureAwait(false);
            var item = campaign.Launched?.Items.SingleOrDefault(value => value.ItemId == source.SourceId);
            if (campaign.Launched?.ProgramId != programId || item is null || item.SystemInstanceId != source.RestrictedSystemInstanceId ||
                AccessReviewCampaignWork.WorkItemIdFor(tenantId, programId, campaignId, item.ItemId, source.Kind) != source.WorkItemId)
                return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The original work differs from its actual frozen campaign/item/system source."));
        }
        if (source.AcknowledgementPersonId is { } personId)
            candidate = candidate with { AcknowledgementPerson = await acknowledgements.CaptureAsync(tenantId, personId, ct).ConfigureAwait(false) };
        return await queue.AuthorizeAssignmentReceiptAsync(tenantId, programId, actor, candidate, commandKind, ct).ConfigureAwait(false);
    }
}
