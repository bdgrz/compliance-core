using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Projections;
using Badger.Features.AccessReviews.Queries;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.Applications.Readers;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>Lists from the Fitz population directory once it has reached the source.</summary>
public sealed class ListAccessPopulationsHandler(IAccessPopulationDirectoryReader directory,
    IDomainEventReader events, IApplicationDirectoryReader applications,
    RestrictedApplicationVisibility visibility)
    : IRequestHandler<ListAccessPopulations, Page<AccessPopulationSummaryView>>
{
    public async ValueTask<Result<Page<AccessPopulationSummaryView>>> HandleAsync(
        IRequestContext<ListAccessPopulations> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return AccessReviewOutcome.Failure<Page<AccessPopulationSummaryView>>(
                RequestErrorKind.Validation, "The population list limit must be between 1 and 200.");
        var instance = await applications.GetInstanceAsync(request.TenantId,
            request.SystemInstanceId, ct).ConfigureAwait(false);
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        if (instance is null || !await visibility.CanReadSystemInstanceAsync(request.TenantId,
                userId, instance.ApplicationId, request.SystemInstanceId, ct)
            .ConfigureAwait(false))
            return AccessReviewOutcome.Failure<Page<AccessPopulationSummaryView>>(
                RequestErrorKind.NotFound, "The populations were not found.");
        var checkpoint = await directory.LoadCheckpointAsync(request.TenantId, ct).ConfigureAwait(false);
        if (!await AccessReviewOutcome.IsCaughtUpAsync(events,
                AccessReviewDirectorySchema.PopulationPattern(request.TenantId), checkpoint, ct)
                .ConfigureAwait(false))
            return AccessReviewOutcome.Failure<Page<AccessPopulationSummaryView>>(
                RequestErrorKind.Conflict, "The population directory has not reached the source.", true);
        Page<AccessPopulationSummaryView> page;
        try
        {
            page = await directory.ListAsync(request.TenantId, request.SystemInstanceId,
                request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return AccessReviewOutcome.Failure<Page<AccessPopulationSummaryView>>(
                RequestErrorKind.Validation, "The population cursor is invalid.");
        }
        return page.Items.Any(item => item.TenantId != request.TenantId ||
                                      item.SystemInstanceId != request.SystemInstanceId)
            ? AccessReviewOutcome.Failure<Page<AccessPopulationSummaryView>>(
                RequestErrorKind.NotFound, "The populations were not found.")
            : Result<Page<AccessPopulationSummaryView>>.Success(page);
    }
}
