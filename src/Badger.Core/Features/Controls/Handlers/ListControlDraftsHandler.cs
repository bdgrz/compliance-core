using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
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
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Queries;
using Badger.Features.Controls.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Programs.Aggregates;
namespace Badger.Features.Controls.Handlers;

public sealed class ListControlDraftsHandler(IControlDraftDirectoryReader directory,
    IAggregateReader reader, ControlDraftListReadConsistency consistency)
    : IRequestHandler<ListControlDrafts, Page<ControlDraftView>>
{
    public async ValueTask<Result<Page<ControlDraftView>>> HandleAsync(
        IRequestContext<ListControlDrafts> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<ControlDraftView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "Limit must be between 1 and 200."));
        var program = await reader.HydrateAsync(new ComplianceProgram(request.TenantId,
            request.ProgramId), ct).ConfigureAwait(false);
        if (!program.IsCreated)
            return Result<Page<ControlDraftView>>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The program was not found."));
        var ready = await consistency.CaptureAsync(request.TenantId, ct)
            .ConfigureAwait(false);
        if (!ready.IsSuccess)
            return Result<Page<ControlDraftView>>.Failure(ready.Error);
        Page<ControlDraftView> page;
        try
        {
            page = await directory.ListProgramAsync(request.TenantId, request.ProgramId,
                request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return Result<Page<ControlDraftView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The control draft cursor is invalid."));
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<Page<ControlDraftView>>.Failure(ControlReadFailure.Of(error));
        }
        var confirmed = await consistency.ConfirmUnchangedAndCaughtUpAsync(request.TenantId, ready.Value, ct).ConfigureAwait(false);
        if (!confirmed.IsSuccess)
            return Result<Page<ControlDraftView>>.Failure(confirmed.Error!);
        return page.Items.Any(item => item.TenantId != request.TenantId ||
                                      item.ProgramId != request.ProgramId)
            ? Result<Page<ControlDraftView>>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The control draft projection has an invalid program scope."))
            : Result<Page<ControlDraftView>>.Success(page);
    }
}
