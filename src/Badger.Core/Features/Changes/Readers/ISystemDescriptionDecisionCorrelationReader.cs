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

/// <summary>
///     Reads every retained impact assessment of a change or an incident in the order it was made. A retained
///     assessment never changes, so a replayed description decision always selects the same one.
/// </summary>
public interface ISystemDescriptionDecisionCorrelationReader
{
    ValueTask<IReadOnlyList<ComplianceImpactAssessmentCorrelation>> ListChangeAssessmentsAsync(Uuid tenantId,
        Uuid programId, Uuid changeId, CancellationToken ct = default);

    ValueTask<IReadOnlyList<ComplianceImpactAssessmentCorrelation>> ListIncidentAssessmentsAsync(Uuid tenantId,
        Uuid programId, Uuid incidentId, CancellationToken ct = default);
}
