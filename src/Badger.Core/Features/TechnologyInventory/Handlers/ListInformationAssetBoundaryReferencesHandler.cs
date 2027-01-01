using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.TechnologyInventory.Queries;
using Badger.Features.TechnologyInventory.Readers;
namespace Badger.Features.TechnologyInventory.Handlers;

public sealed class ListInformationAssetBoundaryReferencesHandler(
    IAggregateReader aggregates, IApplicationBoundaryReferenceDirectory directory,
    ApplicationBoundaryReferenceReadConsistency consistency,
    TechnologyInventoryRestrictedVisibility visibility)
    : IRequestHandler<ListInformationAssetBoundaryReferences,
        Page<ApplicationBoundaryReferenceView>>
{
    public async ValueTask<Result<Page<ApplicationBoundaryReferenceView>>> HandleAsync(
        IRequestContext<ListInformationAssetBoundaryReferences> context, CancellationToken ct)
    {
        var request = context.Request;
        if (InventoryBoundaryReferenceReader.RejectLimit(request.Limit, "information asset")
            is { } rejected)
            return rejected;
        var asset = await aggregates.HydrateAsync(new InformationAsset(
            request.TenantId, request.InformationAssetId), ct).ConfigureAwait(false);
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        var canRead = asset.IsCreated && await visibility.CanReadAssetAsync(request.TenantId,
            userId, asset.Id, asset.Content?.Classification, ct).ConfigureAwait(false);
        if (!canRead)
            return Result<Page<ApplicationBoundaryReferenceView>>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The information asset was not found."));
        var revision = asset.Revision;
        var page = await InventoryBoundaryReferenceReader.ListAsync(true,
            "information asset", "information", request.TenantId, request.InformationAssetId,
            request.Limit, request.Cursor, directory, consistency, ct).ConfigureAwait(false);
        var current = await aggregates.HydrateAsync(new InformationAsset(
            request.TenantId, request.InformationAssetId), ct).ConfigureAwait(false);
        if (!current.IsCreated || !await visibility.CanReadAssetAsync(request.TenantId, userId,
                current.Id, current.Content?.Classification, ct).ConfigureAwait(false))
            return Result<Page<ApplicationBoundaryReferenceView>>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The information asset was not found."));
        if (page.IsSuccess && current.Revision != revision)
            return Result<Page<ApplicationBoundaryReferenceView>>.Failure(new RequestError(
                RequestErrorKind.Conflict,
                "The information asset changed while its references were being read. Retry the query.",
                isTransient: true));
        return page;
    }
}
