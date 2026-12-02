using Bdgrz.Compliance.Features.Incidents.Models;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Features.Incidents.Rules;

// Property names and order are the retained anonymous-object digest contract.
sealed record IncidentAssessmentDigestProjection(
    string Significance,
    string Rationale,
    bool ScopeImpactReviewed,
    bool ControlImpactReviewed,
    bool RiskImpactReviewed,
    bool VendorImpactReviewed,
    IReadOnlyList<string> ImpactDomains,
    IReadOnlyList<ComplianceIncidentAffectedRecordReference> AffectedRecords,
    IReadOnlyList<Uuid> FollowUpWorkIds,
    IReadOnlyList<Uuid> EvidenceArtifactIds,
    bool RequiresSystemDescriptionReview,
    bool CustomerDataAffected,
    bool AvailabilitySlaAffected)
{
    public static IncidentAssessmentDigestProjection From(ComplianceIncidentImpactAssessmentView item) => new(
        item.Significance, item.Rationale, item.ScopeImpactReviewed, item.ControlImpactReviewed,
        item.RiskImpactReviewed, item.VendorImpactReviewed, item.ImpactDomains, item.AffectedRecords,
        item.FollowUpWorkIds, item.EvidenceArtifactIds, item.RequiresSystemDescriptionReview,
        item.CustomerDataAffected, item.AvailabilitySlaAffected);
}
