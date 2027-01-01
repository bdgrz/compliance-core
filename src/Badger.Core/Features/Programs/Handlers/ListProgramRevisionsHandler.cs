using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.History;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Queries;
using Badger.Features.Programs.Readers;
namespace Badger.Features.Programs.Handlers;

public sealed class ListProgramRevisionsHandler(IProgramDirectoryReader directory,
    ProgramHistoryReadConsistency consistency)
    : IRequestHandler<ListProgramRevisions, Page<ProgramRevisionView>>
{
    public async ValueTask<Result<Page<ProgramRevisionView>>> HandleAsync(
        IRequestContext<ListProgramRevisions> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<ProgramRevisionView>>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "The program revision list limit must be between 1 and 200."));
        if (request.MinimumProgramRevision is { } minimum)
        {
            var freshness = await consistency.EnsureAsync(request.TenantId, request.ProgramId,
                minimum, ct).ConfigureAwait(false);
            if (!freshness.IsSuccess)
                return Result<Page<ProgramRevisionView>>.Failure(freshness.Error);
        }
        Page<ProgramRevisionView>? page;
        try
        {
            page = await directory.ListRevisionsAsync(request.TenantId, request.ProgramId,
                request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
        }
        catch (ProgramScopeDirectoryQueryException)
        {
            return Result<Page<ProgramRevisionView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The program revision cursor is invalid."));
        }
        return page is null
            ? Result<Page<ProgramRevisionView>>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The program was not found."))
            : page.Items.Any(item => item.ProgramId != request.ProgramId)
                ? Result<Page<ProgramRevisionView>>.Failure(new RequestError(
                    RequestErrorKind.Conflict, "The program revision projection is incomplete."))
                : Result<Page<ProgramRevisionView>>.Success(page);
    }
}
