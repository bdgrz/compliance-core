using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
using Badger.Features.Boundaries.Readers;
namespace Badger.Features.Boundaries.Handlers;

public sealed class GetBoundaryDecisionHandler(IBoundaryDirectoryReader directory)
    : IRequestHandler<GetBoundaryDecision, BoundaryDecisionView>
{
    public async ValueTask<Result<BoundaryDecisionView>> HandleAsync(
        IRequestContext<GetBoundaryDecision> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            var decision = await directory.GetDecisionAsync(request.TenantId,
                request.BoundaryId, request.DecisionId, ct).ConfigureAwait(false);
            return decision is null
                ? Result<BoundaryDecisionView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The boundary decision was not found."))
                : Result<BoundaryDecisionView>.Success(decision);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<BoundaryDecisionView>.Failure(BoundaryReadFailure.Of(failure));
        }
    }
}
