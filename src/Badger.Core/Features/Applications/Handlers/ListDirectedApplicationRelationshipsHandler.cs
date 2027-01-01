using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Readers;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Applications.Queries;
namespace Badger.Features.Applications.Handlers;

public sealed class ListDirectedApplicationRelationshipsHandler(
    IAggregateReader reader, IApplicationRelationshipDirectory directory,
    ApplicationRelationshipReadConsistency consistency,
    RestrictedApplicationVisibility visibility)
    : IRequestHandler<ListDirectedApplicationRelationships, Page<ApplicationRelationshipView>>
{
    public async ValueTask<Result<Page<ApplicationRelationshipView>>> HandleAsync(
        IRequestContext<ListDirectedApplicationRelationships> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ApplicationId == Uuid.Empty ||
            request.Limit is < 1 or > 200 ||
            request.Direction is not ("outgoing" or "incoming") ||
            request.Cursor is { Length: > 1024 })
            return Result<Page<ApplicationRelationshipView>>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "The relationship direction must be outgoing or incoming and limit must be between 1 and 200."));
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result<Page<ApplicationRelationshipView>>.Failure(new RequestError(
                RequestErrorKind.Unauthorized, "A personal member identity is required."));

        var application = await reader.HydrateApplicationAsync(request.TenantId,
            request.ApplicationId, ct).ConfigureAwait(false);
        if (!application.IsCreated || application.IsRetired ||
            !await visibility.CanReadApplicationAsync(request.TenantId, userId,
                request.ApplicationId, ct).ConfigureAwait(false))
            return Result<Page<ApplicationRelationshipView>>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The application was not found."));

        var fence = await consistency.CaptureAsync(request.TenantId, ct).ConfigureAwait(false);
        if (!fence.IsSuccess)
            return Result<Page<ApplicationRelationshipView>>.Failure(fence.Error);
        Page<ApplicationRelationshipView> page;
        try
        {
            page = await VisibleApplicationPage.ReadAsync(request.Limit, request.Cursor,
                (limit, cursor) => directory.ListAsync(request.TenantId,
                    request.ApplicationId, request.Direction, limit, cursor, ct),
                async relationship =>
                {
                    var counterpartId = request.Direction == "outgoing"
                        ? relationship.TargetApplicationId
                        : relationship.SourceApplicationId;
                    var counterpart = await reader.HydrateApplicationAsync(request.TenantId,
                        counterpartId, ct).ConfigureAwait(false);
                    return counterpart.IsCreated && !counterpart.IsRetired &&
                           await visibility.CanReadApplicationAsync(request.TenantId,
                               userId, counterpartId, ct).ConfigureAwait(false);
                }, relationship => relationship.TenantId == request.TenantId &&
                    (request.Direction == "outgoing"
                        ? relationship.SourceApplicationId
                        : relationship.TargetApplicationId) == request.ApplicationId)
                .ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return Result<Page<ApplicationRelationshipView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The application relationship cursor is invalid."));
        }
        catch (VisibleApplicationPage.ForeignDirectoryItemException)
        {
            return Result<Page<ApplicationRelationshipView>>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The application was not found."));
        }

        var confirmed = await consistency.ConfirmUnchangedAndCaughtUpAsync(request.TenantId,
            fence.Value, ct).ConfigureAwait(false);
        if (!confirmed.IsSuccess)
            return Result<Page<ApplicationRelationshipView>>.Failure(confirmed.Error);
        return Result<Page<ApplicationRelationshipView>>.Success(page);
    }
}
