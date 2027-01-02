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

/// <summary>Reads the retained change and incident assessments from their owning aggregates.</summary>
public sealed class AggregateSystemDescriptionDecisionCorrelationReader(ComplianceIncidentReader incidents, SignificantChangeReader changes)
    : ISystemDescriptionDecisionCorrelationReader
{
    public async ValueTask<IReadOnlyList<ComplianceImpactAssessmentCorrelation>> ListChangeAssessmentsAsync(
        Uuid tenantId, Uuid programId, Uuid changeId, CancellationToken ct = default)
    {
        var change = await changes.ReadAsync(tenantId, programId, changeId, ct).ConfigureAwait(false);
        return change.View is not { } current
            ? []
            : [.. current.Assessments.Select(assessment => new ComplianceImpactAssessmentCorrelation(tenantId, programId,
                changeId, assessment.ContentVersion, SignificantChange.AssessmentSha256(assessment), assessment.AssessedAt,
                assessment.RequiresSystemDescriptionReview))];
    }

    public async ValueTask<IReadOnlyList<ComplianceImpactAssessmentCorrelation>> ListIncidentAssessmentsAsync(
        Uuid tenantId, Uuid programId, Uuid incidentId, CancellationToken ct = default)
    {
        var incident = await incidents.ReadCurrentAsync(tenantId, programId, incidentId, ct).ConfigureAwait(false);
        return incident.Authority is not { } authority
            ? []
            : [.. authority.Assessments.Select(assessment => new ComplianceImpactAssessmentCorrelation(tenantId, programId,
                incidentId, assessment.ContentVersion, assessment.AssessmentSha256, assessment.AssessedAt,
                assessment.RequiresSystemDescriptionReview))];
    }
}
