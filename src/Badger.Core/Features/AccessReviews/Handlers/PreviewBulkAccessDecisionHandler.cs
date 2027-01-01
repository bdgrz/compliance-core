using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Queries;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.Handlers;

public sealed class PreviewBulkAccessDecisionHandler(AccessReviewReader reader,
    RestrictedApplicationVisibility visibility, AccessReviewQueueEligibility eligibility)
    : IRequestHandler<PreviewBulkAccessDecision, BulkAccessDecisionPreview>
{
    public async ValueTask<Result<BulkAccessDecisionPreview>> HandleAsync(
        IRequestContext<PreviewBulkAccessDecision> context, CancellationToken ct)
    {
        try
        {
            return await HandleCoreAsync(context, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<BulkAccessDecisionPreview>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The exact campaign source cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
        }
    }

    async ValueTask<Result<BulkAccessDecisionPreview>> HandleCoreAsync(
        IRequestContext<PreviewBulkAccessDecision> context, CancellationToken ct)
    {
        var request = context.Request;
        var campaign = await reader.ReadCampaignAsync(request.TenantId, request.CampaignId, ct)
            .ConfigureAwait(false);
        var actor = AccessReviewActor.From(context);
        if (campaign.Launched is not { } launched)
            return AccessReviewOutcome.Failure<BulkAccessDecisionPreview>(RequestErrorKind.NotFound,
                "The campaign was not found.");
        foreach (var itemId in request.ItemIds.Distinct())
        {
            var item = launched.Items.FirstOrDefault(candidate => candidate.ItemId == itemId);
            if (item is null || !await visibility.CanReadSystemInstanceAsync(request.TenantId,
                    actor.UserId, item.SystemInstanceId, ct).ConfigureAwait(false) ||
                campaign.CurrentReviewerMemberId(itemId) != actor.MemberId ||
                launched.ProgramId is { } programId &&
                !await eligibility.CanReviewAsync(request.TenantId, programId, actor.MemberId,
                    item.SystemInstanceId, ct).ConfigureAwait(false))
                return AccessReviewOutcome.Failure<BulkAccessDecisionPreview>(
                    RequestErrorKind.NotFound, "The campaign was not found.");
        }
        return BulkAccessDecisions.Preview(campaign, request.ItemIds, request.Decision,
            actor.MemberId, actor.UserId);
    }
}
