using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Snapshots.Aggregates;
using Badger.Features.Snapshots.Models;
using Badger.Features.Snapshots.Queries;
using Badger.Features.Snapshots.Readers;
namespace Badger.Features.Snapshots.Handlers;

public sealed class GetSnapshotHandler(ISnapshotDirectoryReader directory,
    IAggregateReader reader) : IRequestHandler<GetSnapshot, SnapshotView>
{
    public async ValueTask<Result<SnapshotView>> HandleAsync(
        IRequestContext<GetSnapshot> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.MinimumRevision is < 1)
            return Result<SnapshotView>.Failure(new RequestError(RequestErrorKind.Validation,
                "The minimum revision must be positive."));
        var view = await directory.GetAsync(request.TenantId, request.SnapshotId, ct)
            .ConfigureAwait(false);
        if (request.MinimumRevision is { } minimum &&
            (view is null || view.Revision < minimum))
        {
            var source = await reader.HydrateAsync(new ImmutableSnapshot(request.TenantId,
                request.SnapshotId), ct).ConfigureAwait(false);
            if (!source.IsFrozen)
                return Result<SnapshotView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The snapshot was not found."));
            return Result<SnapshotView>.Failure(new RequestError(RequestErrorKind.Conflict,
                minimum > 1
                    ? "The snapshot source has not reached the requested revision."
                    : "The snapshot projection has not reached the requested revision."));
        }
        if (view is null || view.TenantId != request.TenantId ||
            view.SnapshotId != request.SnapshotId)
            return Result<SnapshotView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The snapshot was not found."));
        return SnapshotContentIdentity.MatchesView(view)
            ? Result<SnapshotView>.Success(view)
            : Result<SnapshotView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The stored snapshot manifest failed integrity verification."));
    }
}
