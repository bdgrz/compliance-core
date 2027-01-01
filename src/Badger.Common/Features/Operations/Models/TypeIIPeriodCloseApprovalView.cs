using Cntryl.Portia;
using Badger.Features.Retention.Models;
namespace Badger.Features.Operations.Models;

/// <summary>An executive's immutable decision over one exact close validation.</summary>
public sealed record TypeIIPeriodCloseApprovalView(
    IReadOnlyList<Uuid> AcknowledgedMaterialItemIds,
    string Rationale,
    Uuid ApprovedByMemberId,
    string ApproverRole,
    string ApproverDisplay,
    DateTimeOffset ApprovedAt,
    long ValidatedRevision);
