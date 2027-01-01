using Cntryl.Portia;
using Badger.Features.Commitments.Services;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Queries;
namespace Badger.Features.Commitments.Handlers;

public sealed class GetCommitmentDraftHandler(CommitmentDraftReadConsistency consistency)
    : IRequestHandler<GetCommitmentDraft, CommitmentDraftView>
{
    public ValueTask<Result<CommitmentDraftView>> HandleAsync(
        IRequestContext<GetCommitmentDraft> context, CancellationToken ct) =>
        consistency.GetAsync(context.Request.TenantId, context.Request.ProgramId,
            context.Request.DraftId, context.Request.MinimumRevision, ct);
}
