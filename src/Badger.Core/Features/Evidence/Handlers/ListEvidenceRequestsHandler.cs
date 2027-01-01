using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Queries;
using Badger.Features.Evidence.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evidence.Handlers;

/// <summary>Lists the program's evidence requests in the order opened, composed from their own owner streams.</summary>
public sealed class ListEvidenceRequestsHandler(EvidenceRequestReader requests)
    : IRequestHandler<ListEvidenceRequests, Page<EvidenceRequestView>>
{
    public async ValueTask<Result<Page<EvidenceRequestView>>> HandleAsync(
        IRequestContext<ListEvidenceRequests> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Status is not (null or EvidenceRequest.Open or EvidenceRequest.Fulfilled or
            EvidenceRequest.Cancelled))
            return Result<Page<EvidenceRequestView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The status filter must be open, fulfilled, or cancelled."));
        var snapshot = await requests.ReadAsync(request.TenantId, request.ProgramId, ct).ConfigureAwait(false);
        var items = snapshot.ReadAll().Where(item => request.Status is null || item.Status == request.Status)
            .ToArray();
        return ControlActivationSource.Paginate(items, request.Limit, request.Cursor, "evidence requests");
    }
}
