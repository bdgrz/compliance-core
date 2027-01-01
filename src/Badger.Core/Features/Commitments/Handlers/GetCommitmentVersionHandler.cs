using Cntryl.Portia;
using Badger.Features.Commitments.Services;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Queries;
namespace Badger.Features.Commitments.Handlers;

public sealed class GetCommitmentVersionHandler(CommitmentVersionReadConsistency consistency)
    : IRequestHandler<GetCommitmentVersion, CommitmentVersionView>
{
    public ValueTask<Result<CommitmentVersionView>> HandleAsync(
        IRequestContext<GetCommitmentVersion> context, CancellationToken ct) =>
        consistency.GetAsync(context.Request.TenantId, context.Request.ProgramId,
            context.Request.DraftId, context.Request.Version, ct);
}
