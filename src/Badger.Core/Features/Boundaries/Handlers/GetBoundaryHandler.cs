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
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Boundaries.Handlers;

public sealed class GetBoundaryHandler(IBoundaryDirectoryReader directory,
    BoundaryReader boundaries)
    : IRequestHandler<GetBoundary, BoundaryView>
{
    public async ValueTask<Result<BoundaryView>> HandleAsync(IRequestContext<GetBoundary> context,
        CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            if (request.MinimumRevision is < 1)
                return Result<BoundaryView>.Failure(new RequestError(RequestErrorKind.Validation,
                    "The minimum revision must be positive."));
            var view = await directory.GetAsync(request.TenantId,
                request.BoundaryId, ct).ConfigureAwait(false);
            if (request.MinimumRevision is { } minimum &&
                (view is null || view.Revision < minimum))
            {
                var current = await boundaries.ReadAsync(request.TenantId, request.BoundaryId, ct).ConfigureAwait(false);
                if (!current.IsCreated || !current.IsVisible)
                    return Result<BoundaryView>.Failure(new RequestError(RequestErrorKind.NotFound,
                        "The boundary was not found."));
                return Result<BoundaryView>.Failure(new RequestError(RequestErrorKind.Conflict,
                    current.Revision < minimum
                        ? $"The boundary source has not reached revision {minimum}."
                        : $"The boundary projection has not reached revision {minimum}."));
            }
            return view is null
                ? Result<BoundaryView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The boundary was not found."))
                : Result<BoundaryView>.Success(view);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<BoundaryView>.Failure(BoundaryReadFailure.Of(failure));
        }
    }
}
