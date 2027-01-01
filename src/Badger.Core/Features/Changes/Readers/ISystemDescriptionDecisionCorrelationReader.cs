using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Changes.Readers;

public sealed record ComplianceImpactAssessmentCorrelation(
    Uuid TenantId,
    Uuid ProgramId,
    Uuid RecordId,
    int ContentVersion,
    string AssessmentSha256,
    DateTimeOffset AssessedAt,
    bool RequiresSystemDescriptionReview);

/// <summary>Reads an exact current assessment for system-description decision correlation.</summary>
public interface ISystemDescriptionDecisionCorrelationReader
{
    ValueTask<ComplianceImpactAssessmentCorrelation?> GetCurrentChangeAsync(Uuid tenantId,
        Uuid programId, Uuid changeId, CancellationToken ct = default);

    ValueTask<ComplianceImpactAssessmentCorrelation?> GetCurrentIncidentAsync(Uuid tenantId,
        Uuid programId, Uuid incidentId, CancellationToken ct = default);
}
