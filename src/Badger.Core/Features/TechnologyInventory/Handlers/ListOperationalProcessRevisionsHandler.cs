using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Processes;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Queries;
using Badger.Features.TechnologyInventory.Readers;
namespace Badger.Features.TechnologyInventory.Handlers;

public sealed class ListOperationalProcessRevisionsHandler(IInventoryRegisterReader directory,
    InventoryRegisterReadConsistency consistency)
    : IRequestHandler<ListOperationalProcessRevisions, Page<OperationalProcessView>>
{
    public async ValueTask<Result<Page<OperationalProcessView>>> HandleAsync(
        IRequestContext<ListOperationalProcessRevisions> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<OperationalProcessView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The operational process revision list limit must be between 1 and 200."));
        // Revision rows are written in the same projection batch as the current row.
        var current = await consistency.GetOperationalProcessAsync(request.TenantId, request.OperationalProcessId,
            request.MinimumRevision, ct).ConfigureAwait(false);
        if (!current.IsSuccess)
            return Result<Page<OperationalProcessView>>.Failure(current.Error);
        Page<OperationalProcessView> page;
        try
        {
            page = await directory.ListOperationalProcessRevisionsAsync(request.TenantId, request.OperationalProcessId,
                request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return Result<Page<OperationalProcessView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The operational process revision cursor is invalid."));
        }
        return page.Items.Any(item => item.TenantId != request.TenantId ||
                                      item.OperationalProcessId != request.OperationalProcessId)
            ? Result<Page<OperationalProcessView>>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The operational process revision projection is incomplete.", isTransient: true))
            : Result<Page<OperationalProcessView>>.Success(page);
    }
}
