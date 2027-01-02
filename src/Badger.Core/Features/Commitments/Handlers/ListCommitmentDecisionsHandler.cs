using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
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
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Commitments.Handlers;

public sealed class ListCommitmentDecisionsHandler(ICommitmentDraftDirectoryReader directory,
    CommitmentVersionReadConsistency consistency)
    : IRequestHandler<ListCommitmentDecisions, Page<CommitmentDecisionView>>
{
    public async ValueTask<Result<Page<CommitmentDecisionView>>> HandleAsync(
        IRequestContext<ListCommitmentDecisions> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            if (request.Limit is < 1 or > 200)
                return Result<Page<CommitmentDecisionView>>.Failure(new RequestError(
                    RequestErrorKind.Validation, "The decision list limit must be between 1 and 200."));
            var fresh = await consistency.EnsureDecisionsAsync(request.TenantId, request.ProgramId,
                request.DraftId, ct).ConfigureAwait(false);
            if (!fresh.IsSuccess)
                return Result<Page<CommitmentDecisionView>>.Failure(fresh.Error);
            Page<CommitmentDecisionView> page;
            try
            {
                page = await directory.ListDecisionsAsync(request.TenantId, request.DraftId,
                    request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
            }
            catch (KvDirectoryQueryException)
            {
                return Result<Page<CommitmentDecisionView>>.Failure(new RequestError(
                    RequestErrorKind.Validation, "The decision cursor is invalid."));
            }
            return page.Items.Any(item => item.TenantId != request.TenantId ||
                                          item.ProgramId != request.ProgramId ||
                                          item.DraftId != request.DraftId)
                ? Result<Page<CommitmentDecisionView>>.Failure(new RequestError(
                    RequestErrorKind.Conflict, "The decision projection has an invalid scope."))
                : Result<Page<CommitmentDecisionView>>.Success(page);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<Page<CommitmentDecisionView>>.Failure(CommitmentReadFailure.Of(failure));
        }
    }
}
