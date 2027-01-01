using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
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
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Queries;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>
///     Returns visible campaign items to access-review managers and only visible items assigned
///     to the current reviewer. Anyone without a visible item receives not found.
/// </summary>
public sealed class GetAccessReviewCampaignHandler(AccessReviewReader reader,
    IPermissionAuthorizer permissions, TimeProvider clock,
    RestrictedApplicationVisibility visibility, AccessReviewQueueEligibility eligibility)
    : IRequestHandler<GetAccessReviewCampaign, AccessReviewCampaignView>
{
    public async ValueTask<Result<AccessReviewCampaignView>> HandleAsync(
        IRequestContext<GetAccessReviewCampaign> context, CancellationToken ct)
    {
        try
        {
            return await HandleCoreAsync(context, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<AccessReviewCampaignView>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The exact campaign source cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
        }
    }

    async ValueTask<Result<AccessReviewCampaignView>> HandleCoreAsync(
        IRequestContext<GetAccessReviewCampaign> context, CancellationToken ct)
    {
        var request = context.Request;
        var campaign = await reader.ReadCampaignAsync(request.TenantId, request.CampaignId, ct)
            .ConfigureAwait(false);
        if (campaign.Launched is not { } launched)
            return NotFound();
        var actor = AccessReviewActor.From(context);
        var isManager = await permissions.IsAllowedAsync(request.TenantId, actor.UserId,
            actor.MemberId, RbacPermissions.AccessReviewManage, ct).ConfigureAwait(false);
        if (!isManager && !campaign.IsReviewer(actor.MemberId))
            return NotFound();

        var permittedItems = isManager
            ? launched.Items
            : launched.Items.Where(item =>
                campaign.CurrentReviewerMemberId(item.ItemId) == actor.MemberId).ToArray();
        var visibleInstances = new HashSet<Uuid>();
        foreach (var systemInstanceId in permittedItems.Select(static item => item.SystemInstanceId)
                     .Distinct())
        {
            if (await visibility.CanReadSystemInstanceAsync(request.TenantId, actor.UserId,
                    systemInstanceId, ct).ConfigureAwait(false) &&
                (isManager || launched.ProgramId is not { } programId ||
                 await eligibility.CanReviewAsync(request.TenantId, programId, actor.MemberId,
                     systemInstanceId, ct).ConfigureAwait(false)))
                visibleInstances.Add(systemInstanceId);
        }

        var visibleItemIds = permittedItems.Where(item => visibleInstances.Contains(item.SystemInstanceId))
            .Select(static item => item.ItemId).ToHashSet();
        return visibleItemIds.Count == 0
            ? NotFound()
            : Result<AccessReviewCampaignView>.Success(campaign.ToView(clock.GetUtcNow(),
                item => visibleItemIds.Contains(item.ItemId)));
    }

    static Result<AccessReviewCampaignView> NotFound() =>
        AccessReviewOutcome.Failure<AccessReviewCampaignView>(RequestErrorKind.NotFound,
            "The campaign was not found.");
}
