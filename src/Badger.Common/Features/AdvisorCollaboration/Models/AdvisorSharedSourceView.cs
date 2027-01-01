using Cntryl.Portia;
using Badger.Features.Boundaries.Models;
using Badger.Features.Controls.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Policies.Models;
using Badger.Features.Readiness.Models;
namespace Badger.Features.AdvisorCollaboration.Models;

/// <summary>One exact source view returned only through its active advisor handoff.</summary>
public sealed record AdvisorSharedSourceView(Uuid TenantId, Uuid ProgramId, Uuid HandoffId,
    AdvisorRecordVersion SelectedSource, ControlDraftContent? ControlDraftContent,
    ControlVersionView? ControlVersion, PolicyContent? PolicyDraftContent,
    PolicyVersionView? PolicyVersion, EvidenceArtifactMetadataView? EvidenceArtifact,
    ReadinessGapView? ReadinessGap, BoundaryScopeEntry? BoundaryQuestion);
