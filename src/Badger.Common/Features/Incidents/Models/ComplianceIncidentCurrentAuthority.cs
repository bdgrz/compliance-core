using Badger.Features.Proofs.Models;
namespace Badger.Features.Incidents.Models;

/// <summary>Active incident gates and lightweight immutable assessment commitments; historical bodies are not retained here.</summary>
public sealed record ComplianceIncidentCurrentAuthority(ImmutableContentRef VersionContent, ImmutableContentRef? AssessmentContent,
    ImmutableContentRef? DecisionContent, ImmutableContentRef? ResolutionContent, IReadOnlyList<ComplianceIncidentAssessmentToken> Assessments);
