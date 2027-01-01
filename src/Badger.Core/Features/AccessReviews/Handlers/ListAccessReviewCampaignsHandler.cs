using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Projections;
using Badger.Features.AccessReviews.Queries;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>Lists from the Fitz campaign directory once it has reached the source.</summary>
public sealed class ListAccessReviewCampaignsHandler(IAccessReviewCampaignDirectoryReader directory,
    IDomainEventReader events, AccessReviewReader reader, IAggregateReader aggregates,
    RestrictedApplicationVisibility visibility)
    : IRequestHandler<ListAccessReviewCampaigns, Page<AccessReviewCampaignSummaryView>>
{
    public async ValueTask<Result<Page<AccessReviewCampaignSummaryView>>> HandleAsync(
        IRequestContext<ListAccessReviewCampaigns> context, CancellationToken ct)
    {
        try
        {
            return await HandleCoreAsync(context, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<Page<AccessReviewCampaignSummaryView>>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The exact campaign source cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
        }
    }

    async ValueTask<Result<Page<AccessReviewCampaignSummaryView>>> HandleCoreAsync(
        IRequestContext<ListAccessReviewCampaigns> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return AccessReviewOutcome.Failure<Page<AccessReviewCampaignSummaryView>>(
                RequestErrorKind.Validation, "The campaign list limit must be between 1 and 200.");
        var checkpoint = await directory.LoadCheckpointAsync(request.TenantId, ct).ConfigureAwait(false);
        if (!await AccessReviewOutcome.IsCaughtUpAsync(events,
                AccessReviewDirectorySchema.CampaignPattern(request.TenantId), checkpoint, ct)
                .ConfigureAwait(false))
            return AccessReviewOutcome.Failure<Page<AccessReviewCampaignSummaryView>>(
                RequestErrorKind.Conflict, "The campaign directory has not reached the source.", true);
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        Page<AccessReviewCampaignSummaryView> page;
        var visibleItemCounts = new Dictionary<Uuid, int>();
        try
        {
            page = await VisibleApplicationPage.ReadAsync(request.Limit ?? 50, request.Cursor,
                (limit, cursor) => directory.ListAsync(request.TenantId, limit, cursor, ct),
                async item =>
                {
                    var campaign = await aggregates.HydrateAsync(new AccessReviewCampaign(
                        request.TenantId, item.CampaignId), ct).ConfigureAwait(false);
                    if (campaign.Launched is not { } launchFact)
                        return false;
                    var launched = await reader.LaunchOfAsync(request.TenantId, launchFact, ct)
                        .ConfigureAwait(false);
                    var visibleInstances = new HashSet<Uuid>();
                    foreach (var systemInstanceId in launched.Items.Select(
                                 static reviewItem => reviewItem.SystemInstanceId).Distinct())
                    {
                        if (await visibility.CanReadSystemInstanceAsync(request.TenantId, userId,
                                systemInstanceId, ct).ConfigureAwait(false))
                            visibleInstances.Add(systemInstanceId);
                    }
                    var count = launched.Items.Count(reviewItem =>
                        visibleInstances.Contains(reviewItem.SystemInstanceId));
                    visibleItemCounts[item.CampaignId] = count;
                    return count > 0;
                }, item => item.TenantId == request.TenantId).ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return AccessReviewOutcome.Failure<Page<AccessReviewCampaignSummaryView>>(
                RequestErrorKind.Validation, "The campaign cursor is invalid.");
        }
        catch (VisibleApplicationPage.ForeignDirectoryItemException)
        {
            return AccessReviewOutcome.Failure<Page<AccessReviewCampaignSummaryView>>(
                RequestErrorKind.NotFound, "The campaigns were not found.");
        }
        return Result<Page<AccessReviewCampaignSummaryView>>.Success(page with
        {
            Items = [.. page.Items.Select(item => item with
            {
                ItemCount = visibleItemCounts[item.CampaignId],
            })],
        });
    }
}
