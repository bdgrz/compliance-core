using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.Controls.History;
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
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Queries;
using Badger.Features.Controls.Readers;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Controls.Handlers;

public sealed class ListControlDraftRevisionsHandler(IControlDraftHistoryDirectoryReader directory,
    ControlDraftHistoryReadConsistency consistency)
    : IRequestHandler<ListControlDraftRevisions, Page<ControlDraftRevisionView>>
{
    public async ValueTask<Result<Page<ControlDraftRevisionView>>> HandleAsync(
        IRequestContext<ListControlDraftRevisions> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<ControlDraftRevisionView>>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "The control draft revision list limit must be between 1 and 200."));
        var freshness = await consistency.EnsureAsync(request.TenantId, request.ProgramId,
            request.ControlId, request.MinimumControlDraftRevision, ct).ConfigureAwait(false);
        if (!freshness.IsSuccess)
            return Result<Page<ControlDraftRevisionView>>.Failure(freshness.Error);
        Page<ControlDraftRevisionView> page;
        try
        {
            page = await directory.ListRevisionsAsync(request.TenantId, request.ControlId,
                request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return Result<Page<ControlDraftRevisionView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The control draft revision cursor is invalid."));
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<Page<ControlDraftRevisionView>>.Failure(ControlReadFailure.Of(error));
        }
        return page.Items.Any(item => item.TenantId != request.TenantId ||
                                      item.ProgramId != request.ProgramId ||
                                      item.ControlId != request.ControlId)
            ? Result<Page<ControlDraftRevisionView>>.Failure(new RequestError(
                RequestErrorKind.Conflict,
                "The control draft history projection is incomplete.", isTransient: true))
            : Result<Page<ControlDraftRevisionView>>.Success(page);
    }
}
