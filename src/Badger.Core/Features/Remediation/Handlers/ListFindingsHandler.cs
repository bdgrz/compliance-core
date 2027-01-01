using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Queries;
using Badger.Features.Remediation.Readers;
namespace Badger.Features.Remediation.Handlers;

/// <summary>Lists findings with their readiness status evaluated at read time.</summary>
public sealed class ListFindingsHandler(FindingReader findings, TimeProvider clock)
    : IRequestHandler<ListFindings, Page<FindingView>>
{
    public async ValueTask<Result<Page<FindingView>>> HandleAsync(IRequestContext<ListFindings> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.ReadinessStatus is not (null or FindingStates.Closed or FindingStates.Remediated or
            FindingStates.Accepted or FindingStates.Overdue or FindingStates.Unresolved))
            return Result<Page<FindingView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The readiness status filter must be closed, remediated, accepted, overdue, or unresolved."));
        var source = await findings.ReadAsync(request.TenantId, request.ProgramId, clock.GetUtcNow(), ct)
            .ConfigureAwait(false);
        if (!source.IsSuccess)
            return Result<Page<FindingView>>.Failure(source.Error);
        var items = source.Value.Findings.Where(finding =>
            request.ReadinessStatus is null || finding.ReadinessStatus == request.ReadinessStatus).ToArray();
        return ControlActivationSource.Paginate(items, request.Limit, request.Cursor, "findings");
    }
}
