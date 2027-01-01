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
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Services;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Queries;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Programs.Readers;
namespace Badger.Features.Boundaries.Handlers;

public sealed class ListProgramBoundariesHandler(IBoundaryDirectoryReader directory,
    IProgramDirectoryReader programs, ProgramSetupWorkReadConsistency? consistency = null)
    : IRequestHandler<ListProgramBoundaries, Page<BoundaryView>>
{
    public async ValueTask<Result<Page<BoundaryView>>> HandleAsync(
        IRequestContext<ListProgramBoundaries> context, CancellationToken ct)
    {
        try
        {
            var request = context.Request;
            if (request.Limit is < 1 or > 200)
                return Result<Page<BoundaryView>>.Failure(new RequestError(RequestErrorKind.Validation,
                    "The boundary list limit must be between 1 and 200."));
            var program = await programs.GetAsync(request.TenantId, request.ProgramId, ct)
                .ConfigureAwait(false);
            if (program is null || program.TenantId != request.TenantId ||
                program.ProgramId != request.ProgramId)
                return Result<Page<BoundaryView>>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The program was not found."));
            ProgramSetupWorkReadFence? fence = null;
            if (consistency is not null)
            {
                var captured = await consistency.CaptureAsync(request.TenantId, ct).ConfigureAwait(false);
                if (!captured.IsSuccess)
                    return Result<Page<BoundaryView>>.Failure(captured.Error!);
                fence = captured.Value;
            }
            Page<BoundaryView> page;
            try
            {
                page = await directory.ListProgramAsync(request.TenantId, request.ProgramId,
                    request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
            }
            catch (ProgramScopeDirectoryQueryException)
            {
                return Result<Page<BoundaryView>>.Failure(new RequestError(RequestErrorKind.Validation,
                    "The boundary cursor is invalid."));
            }
            if (consistency is not null && fence is not null)
            {
                var confirmed = await consistency.ConfirmUnchangedAndCaughtUpAsync(request.TenantId, fence, ct).ConfigureAwait(false);
                if (!confirmed.IsSuccess)
                    return Result<Page<BoundaryView>>.Failure(confirmed.Error!);
            }
            return page.Items.Any(item => item.TenantId != request.TenantId ||
                                          item.ProgramId != request.ProgramId)
                ? Result<Page<BoundaryView>>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The boundary projection has an invalid program scope."))
                : Result<Page<BoundaryView>>.Success(page);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<Page<BoundaryView>>.Failure(BoundaryReadFailure.Of(failure));
        }
    }
}
