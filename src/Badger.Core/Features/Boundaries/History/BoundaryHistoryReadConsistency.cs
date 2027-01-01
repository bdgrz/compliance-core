using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Boundaries.History;

public sealed class BoundaryHistoryReadConsistency(IBoundaryDirectoryReader directory,
    BoundaryReader boundaries)
{
    public async ValueTask<Result> EnsureAsync(Uuid tenantId, Uuid boundaryId,
        long minimumRevision, CancellationToken ct)
    {
        try
        {
            if (minimumRevision < 1)
                return Result.Failure(new RequestError(RequestErrorKind.Validation,
                    "The minimum boundary revision must be positive."));
            var view = await directory.GetAsync(tenantId, boundaryId, ct).ConfigureAwait(false);
            if (view is not null && view.Revision >= minimumRevision)
                return Result.Success;
            var source = await boundaries.ReadAsync(tenantId, boundaryId, ct).ConfigureAwait(false);
            if (!source.IsCreated || !source.IsVisible)
                return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The boundary was not found."));
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                source.Revision < minimumRevision
                    ? $"The boundary source has not reached revision {minimumRevision}."
                    : $"The boundary projection has not reached revision {minimumRevision}."));
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result.Failure(BoundaryReadFailure.Of(failure));
        }
    }
}
