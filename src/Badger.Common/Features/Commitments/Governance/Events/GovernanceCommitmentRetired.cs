using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Commitments.Governance.Models;
namespace Badger.Features.Commitments.Governance.Events;

[Discriminator("bdgrz.commitment.governance.commitmentretired", 1)]
public sealed record GovernanceCommitmentRetired(Uuid TenantId, Uuid ProgramId, Uuid CommitmentId, long Revision, Uuid CommandId, string IntentSha256, Uuid ActorId, DateTimeOffset OccurredAt, DateOnly EffectiveOn, string Reason)
    : CommitmentGovernanceFact(TenantId, ProgramId, CommitmentId, Revision, CommandId, IntentSha256, ActorId, OccurredAt);
