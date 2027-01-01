using Cntryl.Portia;
using IncidentAggregate = Badger.Features.Incidents.Aggregates.ComplianceIncident;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Changes.Aggregates;
using Badger.Features.Incidents.Aggregates;
using Badger.Features.Incidents.Readers;
namespace Badger.Features.Changes.Readers;

/// <summary>Reads exact current change and incident assessment facts from their owning aggregates.</summary>
public sealed class AggregateSystemDescriptionDecisionCorrelationReader(ComplianceIncidentReader incidents, SignificantChangeReader changes)
    : ISystemDescriptionDecisionCorrelationReader
{
    public async ValueTask<ComplianceImpactAssessmentCorrelation?> GetCurrentChangeAsync(
        Uuid tenantId, Uuid programId, Uuid changeId, CancellationToken ct = default)
    {
        var change = await changes.ReadAsync(tenantId, programId, changeId, ct)
            .ConfigureAwait(false);
        if (change.View is not { CurrentAssessment: { } assessment } current ||
            current.TenantId != tenantId || current.ProgramId != programId ||
            current.SignificantChangeId != changeId ||
            assessment.ContentVersion != current.CurrentVersionNumber)
            return null;
        return new ComplianceImpactAssessmentCorrelation(tenantId, programId, changeId,
            assessment.ContentVersion, SignificantChange.AssessmentSha256(assessment),
            assessment.AssessedAt, assessment.RequiresSystemDescriptionReview);
    }

    public async ValueTask<ComplianceImpactAssessmentCorrelation?> GetCurrentIncidentAsync(
        Uuid tenantId, Uuid programId, Uuid incidentId, CancellationToken ct = default)
    {
        var incident = await incidents.ReadCurrentAsync(tenantId, programId, incidentId, ct)
            .ConfigureAwait(false);
        if (incident.View is not { CurrentAssessment: { } assessment } current ||
            current.TenantId != tenantId || current.ProgramId != programId ||
            current.ComplianceIncidentId != incidentId ||
            assessment.ContentVersion != current.CurrentVersionNumber)
            return null;
        return new ComplianceImpactAssessmentCorrelation(tenantId, programId, incidentId,
            assessment.ContentVersion, IncidentAggregate.AssessmentSha256(assessment),
            assessment.AssessedAt, assessment.RequiresSystemDescriptionReview);
    }
}
