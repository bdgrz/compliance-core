using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Commitments.History;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Queries;
using Badger.Features.Commitments.Readers;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Commitments.Handlers;

public sealed class ListCommitmentDraftRevisionsHandler(
    ICommitmentDraftHistoryDirectoryReader directory,
    CommitmentDraftHistoryReadConsistency consistency)
    : IRequestHandler<ListCommitmentDraftRevisions, Page<CommitmentDraftRevisionView>>
{
    public async ValueTask<Result<Page<CommitmentDraftRevisionView>>> HandleAsync(
        IRequestContext<ListCommitmentDraftRevisions> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            if (request.Limit is < 1 or > 200)
                return Result<Page<CommitmentDraftRevisionView>>.Failure(new RequestError(
                    RequestErrorKind.Validation,
                    "The draft revision list limit must be between 1 and 200."));
            var fresh = await consistency.EnsureAsync(request.TenantId, request.ProgramId,
                request.DraftId, request.MinimumDraftRevision, ct).ConfigureAwait(false);
            if (!fresh.IsSuccess)
                return Result<Page<CommitmentDraftRevisionView>>.Failure(fresh.Error);
            Page<CommitmentDraftRevisionView> page;
            try
            {
                page = await directory.ListRevisionsAsync(request.TenantId, request.DraftId,
                    request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
            }
            catch (KvDirectoryQueryException)
            {
                return Result<Page<CommitmentDraftRevisionView>>.Failure(new RequestError(
                    RequestErrorKind.Validation, "The draft revision cursor is invalid."));
            }
            return page.Items.Any(item => item.TenantId != request.TenantId ||
                                          item.ProgramId != request.ProgramId ||
                                          item.DraftId != request.DraftId)
                ? Result<Page<CommitmentDraftRevisionView>>.Failure(new RequestError(
                    RequestErrorKind.Conflict,
                    "The draft history projection has an invalid scope."))
                : Result<Page<CommitmentDraftRevisionView>>.Success(page);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<Page<CommitmentDraftRevisionView>>.Failure(CommitmentReadFailure.Of(failure));
        }
    }
}
