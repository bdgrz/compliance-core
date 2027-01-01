using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.History;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
using Badger.Features.Boundaries.Readers;
namespace Badger.Features.Boundaries.Handlers;

public sealed class GetBoundaryVersionHandler(IBoundaryDirectoryReader directory,
    BoundaryHistoryReadConsistency consistency)
    : IRequestHandler<GetBoundaryVersion, BoundaryVersionView>
{
    public async ValueTask<Result<BoundaryVersionView>> HandleAsync(
        IRequestContext<GetBoundaryVersion> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            if (request.MinimumBoundaryRevision is { } minimum)
            {
                var freshness = await consistency.EnsureAsync(request.TenantId, request.BoundaryId,
                    minimum, ct).ConfigureAwait(false);
                if (!freshness.IsSuccess)
                    return Result<BoundaryVersionView>.Failure(freshness.Error);
            }
            var version = await directory.GetVersionAsync(request.TenantId, request.BoundaryId,
                request.VersionId, ct).ConfigureAwait(false);
            return version is null
                ? Result<BoundaryVersionView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The boundary version was not found."))
                : Result<BoundaryVersionView>.Success(version);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<BoundaryVersionView>.Failure(BoundaryReadFailure.Of(failure));
        }
    }
}
