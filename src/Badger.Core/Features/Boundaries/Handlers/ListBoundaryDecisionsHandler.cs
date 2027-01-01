using Badger.Features.Programs.Readers;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Commitments.Rules;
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
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Boundaries.Handlers;

public sealed class ListBoundaryDecisionsHandler(IBoundaryDirectoryReader directory)
    : IRequestHandler<ListBoundaryDecisions, Page<BoundaryDecisionView>>
{
    public async ValueTask<Result<Page<BoundaryDecisionView>>> HandleAsync(
        IRequestContext<ListBoundaryDecisions> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            if (request.Limit is < 1 or > 200)
                return Result<Page<BoundaryDecisionView>>.Failure(new RequestError(
                    RequestErrorKind.Validation, "The boundary decision list limit must be between 1 and 200."));
            Page<BoundaryDecisionView>? page;
            try
            {
                page = await directory.ListDecisionsAsync(request.TenantId,
                    request.BoundaryId, request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
            }
            catch (ProgramScopeDirectoryQueryException)
            {
                return Result<Page<BoundaryDecisionView>>.Failure(new RequestError(
                    RequestErrorKind.Validation, "The boundary decision cursor is invalid."));
            }
            return page is null
                ? Result<Page<BoundaryDecisionView>>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The boundary was not found."))
                : page.Items.Any(item => item.TenantId != request.TenantId ||
                                         item.BoundaryId != request.BoundaryId)
                    ? Result<Page<BoundaryDecisionView>>.Failure(new RequestError(
                        RequestErrorKind.Conflict, "The boundary decision projection has an invalid scope."))
                    : Result<Page<BoundaryDecisionView>>.Success(page);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<Page<BoundaryDecisionView>>.Failure(BoundaryReadFailure.Of(failure));
        }
    }
}
