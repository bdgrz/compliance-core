using Cntryl.Portia;
using Badger.Features.Commitments.Services;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Queries;
namespace Badger.Features.Commitments.Handlers;

public sealed class PreviewCommitmentImpactHandler(CommitmentImpactService service)
    : IRequestHandler<PreviewCommitmentImpact, CommitmentImpactPreview>
{
    public ValueTask<Result<CommitmentImpactPreview>> HandleAsync(
        IRequestContext<PreviewCommitmentImpact> context, CancellationToken ct) =>
        service.PreviewAsync(context.Request, ct);
}
