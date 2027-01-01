using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Queries;
using Badger.Features.Commitments.Readers;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Commitments.Handlers;

public sealed class GetCommitmentDraftRevisionHandler(
    ICommitmentDraftDirectoryReader directory, CommitmentDraftReadConsistency consistency)
    : IRequestHandler<GetCommitmentDraftRevision, CommitmentDraftRevisionView>
{
    public async ValueTask<Result<CommitmentDraftRevisionView>> HandleAsync(
        IRequestContext<GetCommitmentDraftRevision> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            if (request.Revision < 1)
                return Result<CommitmentDraftRevisionView>.Failure(new RequestError(
                    RequestErrorKind.Validation, "The draft revision must be positive."));
            var freshness = await consistency.GetAsync(request.TenantId, request.ProgramId,
                request.DraftId, request.Revision, ct).ConfigureAwait(false);
            if (!freshness.IsSuccess)
                return Result<CommitmentDraftRevisionView>.Failure(freshness.Error);
            var revision = await directory.GetRevisionAsync(request.TenantId, request.DraftId,
                request.Revision, ct).ConfigureAwait(false);
            return revision is not null && revision.TenantId == request.TenantId &&
                   revision.ProgramId == request.ProgramId && revision.DraftId == request.DraftId
                ? Result<CommitmentDraftRevisionView>.Success(revision)
                : Result<CommitmentDraftRevisionView>.Failure(new RequestError(
                    RequestErrorKind.Conflict, "The draft revision projection is incomplete.",
                    isTransient: true));
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<CommitmentDraftRevisionView>.Failure(CommitmentReadFailure.Of(failure));
        }
    }
}
