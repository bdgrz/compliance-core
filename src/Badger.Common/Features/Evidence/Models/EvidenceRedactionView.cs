using Cntryl.Portia;
using Badger.Features.PolicyDistribution.Queries;
namespace Badger.Features.Evidence.Models;

/// <summary>Retained lineage and current approval availability; it never authorizes disclosure.</summary>
public sealed record EvidenceRedactionView(Uuid TenantId, Uuid RedactionId, long Revision,
    IReadOnlyList<EvidenceRedactionPreparationView> Preparations,
    IReadOnlyList<EvidenceRedactionApprovalView> Approvals,
    string OriginalState, string DerivedState, bool ApprovalCurrent,
    EvidenceRedactionRejectionFact? Rejection = null);
