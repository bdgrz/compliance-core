using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Remediation.Models;

/// <summary>The verification and closure review decision for a finding.</summary>
public sealed record FindingClosureView(Uuid DecisionId, string VerificationRationale,
    IReadOnlyList<EvidenceReference> ResolutionEvidence, string Rationale, Uuid CloserMemberId,
    ActorReference ClosedBy, DateTimeOffset ClosedAt, Uuid? SeparationOfDutiesWaiverId = null,
    Uuid? ClosureId = null, long? ProposalRevision = null,
    IReadOnlyList<FindingClosureArtifactVersion>? ResolutionArtifactVersions = null);
