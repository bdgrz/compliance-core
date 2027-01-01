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
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Models;
using Badger.Features.Incidents.Queries;
using Badger.Features.Incidents.Readers;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.Incidents.Handlers;

public sealed class GetComplianceImpactAssessmentHandler(ComplianceIncidentReader incidents, RestrictedComplianceRecordVisibility visibility,
    ComplianceIncidentReadConsistency consistency) : IRequestHandler<GetComplianceImpactAssessment, ComplianceIncidentImpactAssessmentView>
{
    public async ValueTask<Result<ComplianceIncidentImpactAssessmentView>> HandleAsync(IRequestContext<GetComplianceImpactAssessment> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty || request.IncidentId == Uuid.Empty)
            return Result<ComplianceIncidentImpactAssessmentView>.Failure(new RequestError(RequestErrorKind.Validation, "Tenant, program and incident identities are required."));
        try
        {
            var snapshot = await incidents.ReadAsync(request.TenantId, request.ProgramId, request.IncidentId, ct).ConfigureAwait(false);
            if (snapshot.View is not { Current: { } version, CurrentAssessment: { } assessment } view ||
                !await visibility.CanReadAsync(request.TenantId, context.Actor, version.Content.HandlingClass,
                    view.Assessments.Select(item => item.AssessedByMemberId).ToArray(), ct).ConfigureAwait(false))
                return Result<ComplianceIncidentImpactAssessmentView>.Failure(new RequestError(RequestErrorKind.NotFound, "The current compliance-incident assessment was not found."));
            var confirmed = await consistency.ConfirmAsync(snapshot, ct).ConfigureAwait(false);
            return confirmed.IsSuccess ? Result<ComplianceIncidentImpactAssessmentView>.Success(assessment) : Result<ComplianceIncidentImpactAssessmentView>.Failure(confirmed.Error!);
        }
        catch (ImmutableContentIntegrityException exception)
        { return Result<ComplianceIncidentImpactAssessmentView>.Failure(IncidentOperations.ContentFailure(exception)); }
    }
}
