using Cntryl.Portia;
using Badger.Features.Examinations.History;
using Badger.Features.Evidence.Events;
using Badger.Features.Retention.Events;
using Badger.Features.Retention.Models;
namespace Badger.Features.Examinations.Models;

sealed record EvidenceGovernanceTypeIBaselineSourceContent(
    DateOnly AsOf,
    Uuid ProgramId,
    Uuid ArtifactId,
    long ArtifactRevision,
    EvidenceArtifactRegistered Registration,
    string ArtifactState,
    string? ArtifactStateReason,
    IReadOnlyList<EvidenceGovernanceSourceEvent> ArtifactHistory,
    IReadOnlyList<EvidenceGovernanceSourceEvent> SupportHistory,
    IReadOnlyList<EvidenceGovernanceSourceEvent> RelatedGovernanceHistory,
    EvidenceHandlingPolicyView? HandlingPolicy,
    ArtifactRetentionBasisRecorded? RetentionBasis,
    IReadOnlyList<ArtifactLegalHoldView> LegalHolds);
