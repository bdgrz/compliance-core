using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Events;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Controls.Models;

/// <summary>
///     Withdraws a pending successor draft or retirement proposal at its exact revision. The
///     current approved version stays effective; the <see cref="ControlDraftRevised" /> raised in
///     the same commit restores its content on a new revision so stale decisions cannot apply.
/// </summary>
/// <param name="Kind">successor or retirement.</param>
/// <param name="TargetId">The withdrawn successor version ID or retirement proposal ID.</param>
/// <param name="CurrentVersionId">The approved version that remains current.</param>
public sealed record ControlProposalWithdrawnContent(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    Uuid DecisionId, string Kind, Uuid TargetId, Uuid CurrentVersionId, long Revision,
    string Rationale, Uuid ActorMemberId, ActorReference Actor, DateTimeOffset WithdrawnAt)
    : IControlMutationContent;
