using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Changes.Services;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Models;
using Badger.Features.Incidents.Queries;
using Badger.Features.Incidents.Readers;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.Incidents.Handlers;

public sealed class GetComplianceIncidentHandler(ComplianceIncidentReader changes,
    RestrictedComplianceRecordVisibility visibility, ComplianceIncidentReadConsistency consistency)
    : IRequestHandler<GetComplianceIncident, ComplianceIncidentView>
{
    public async ValueTask<Result<ComplianceIncidentView>> HandleAsync(
        IRequestContext<GetComplianceIncident> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.IncidentId == Uuid.Empty)
            return Result<ComplianceIncidentView>.Failure(new RequestError(RequestErrorKind.Validation,
                "Tenant, program, and compliance-incident identities are required."));

        try
        {
            var snapshot = await changes.ReadAsync(request.TenantId, request.ProgramId, request.IncidentId, ct).ConfigureAwait(false);
            if (snapshot.View is not { Current: { } current } view ||
                !await visibility.CanReadAsync(request.TenantId, context.Actor, current.Content.HandlingClass,
                    view.Assessments.Select(item => item.AssessedByMemberId).ToArray(), ct).ConfigureAwait(false))
                return Result<ComplianceIncidentView>.Failure(new RequestError(RequestErrorKind.NotFound, "The compliance incident was not found."));
            var confirmed = await consistency.ConfirmAsync(snapshot, ct).ConfigureAwait(false);
            return confirmed.IsSuccess ? Result<ComplianceIncidentView>.Success(view) : Result<ComplianceIncidentView>.Failure(confirmed.Error!);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<ComplianceIncidentView>.Failure(IncidentOperations.ContentFailure(exception));
        }
    }
}
