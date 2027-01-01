using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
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
using Badger.Features.Programs.Aggregates;
namespace Badger.Features.Commitments.Handlers;

public sealed class ListCommitmentDraftsHandler(ICommitmentDraftDirectoryReader directory,
    IAggregateReader reader, CommitmentDraftListReadConsistency consistency)
    : IRequestHandler<ListCommitmentDrafts, Page<CommitmentDraftView>>
{
    public async ValueTask<Result<Page<CommitmentDraftView>>> HandleAsync(
        IRequestContext<ListCommitmentDrafts> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            if (request.Limit is < 1 or > 200)
                return Result<Page<CommitmentDraftView>>.Failure(new RequestError(
                    RequestErrorKind.Validation, "Limit must be between 1 and 200."));
            var program = await reader.HydrateAsync(new ComplianceProgram(request.TenantId,
                request.ProgramId), ct).ConfigureAwait(false);
            if (!program.IsCreated)
                return Result<Page<CommitmentDraftView>>.Failure(new RequestError(
                    RequestErrorKind.NotFound, "The program was not found."));
            var ready = await consistency.CaptureFenceAsync(request.TenantId, ct)
                .ConfigureAwait(false);
            if (!ready.IsSuccess)
                return Result<Page<CommitmentDraftView>>.Failure(ready.Error);
            Page<CommitmentDraftView> page;
            try
            {
                page = await directory.ListProgramAsync(request.TenantId, request.ProgramId,
                    request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
            }
            catch (KvDirectoryQueryException)
            {
                return Result<Page<CommitmentDraftView>>.Failure(new RequestError(
                    RequestErrorKind.Validation, "The draft cursor is invalid."));
            }
            var confirmed = await consistency.ConfirmUnchangedAndCaughtUpAsync(request.TenantId, ready.Value, ct).ConfigureAwait(false);
            if (!confirmed.IsSuccess)
                return Result<Page<CommitmentDraftView>>.Failure(confirmed.Error!);
            return page.Items.Any(item => item.TenantId != request.TenantId ||
                                          item.ProgramId != request.ProgramId)
                ? Result<Page<CommitmentDraftView>>.Failure(new RequestError(
                    RequestErrorKind.Conflict, "The draft projection has an invalid program scope."))
                : Result<Page<CommitmentDraftView>>.Success(page);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<Page<CommitmentDraftView>>.Failure(CommitmentReadFailure.Of(failure));
        }
    }
}
