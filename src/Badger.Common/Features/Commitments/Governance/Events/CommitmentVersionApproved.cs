using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Commitments.Governance.Models;
namespace Badger.Features.Commitments.Governance.Events;

[Discriminator("bdgrz.commitment.governance.commitmentversionapproved", 1)]
public sealed record CommitmentVersionApproved(Uuid TenantId, Uuid ProgramId, Uuid CommitmentId, long Revision, Uuid CommandId, string IntentSha256, Uuid ActorId, DateTimeOffset OccurredAt, ApprovedCommitment Approved, SeparationOfDutiesWaiverProof? Waiver)
    : CommitmentGovernanceFact(TenantId, ProgramId, CommitmentId, Revision, CommandId, IntentSha256, ActorId, OccurredAt);
