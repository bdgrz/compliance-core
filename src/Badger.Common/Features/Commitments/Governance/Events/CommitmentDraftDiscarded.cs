using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Commitments.Governance.Models;
namespace Badger.Features.Commitments.Governance.Events;

[Discriminator("bdgrz.commitment.governance.commitmentdraftdiscarded", 1)]
public sealed record CommitmentDraftDiscarded(Uuid TenantId, Uuid ProgramId, Uuid CommitmentId, long Revision, Uuid CommandId, string IntentSha256, Uuid ActorId, DateTimeOffset OccurredAt)
    : CommitmentGovernanceFact(TenantId, ProgramId, CommitmentId, Revision, CommandId, IntentSha256, ActorId, OccurredAt);
