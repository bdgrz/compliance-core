using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.History;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
using Badger.Features.Boundaries.Readers;
namespace Badger.Features.Boundaries.Handlers;

public sealed class GetEffectiveBoundaryVersionHandler(IBoundaryDirectoryReader directory,
    BoundaryHistoryReadConsistency consistency)
    : IRequestHandler<GetEffectiveBoundaryVersion, BoundaryVersionView>
{
    public async ValueTask<Result<BoundaryVersionView>> HandleAsync(
        IRequestContext<GetEffectiveBoundaryVersion> context, CancellationToken ct)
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
            var version = await directory.GetEffectiveVersionAsync(request.TenantId,
                request.BoundaryId, request.EffectiveOn, ct).ConfigureAwait(false);
            return version is null
                ? Result<BoundaryVersionView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "No approved boundary version was effective on that date."))
                : Result<BoundaryVersionView>.Success(version);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<BoundaryVersionView>.Failure(BoundaryReadFailure.Of(failure));
        }
    }
}
