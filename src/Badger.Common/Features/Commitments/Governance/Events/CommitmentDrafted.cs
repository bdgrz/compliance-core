using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Commitments.Governance.Models;
namespace Badger.Features.Commitments.Governance.Events;

[Discriminator("bdgrz.commitment.governance.commitmentdrafted", 1)]
public sealed record CommitmentDrafted(Uuid TenantId, Uuid ProgramId, Uuid CommitmentId, long Revision, Uuid CommandId, string IntentSha256, Uuid ActorId, DateTimeOffset OccurredAt, string Kind, string Identifier, CommitmentTerms Terms)
    : CommitmentGovernanceFact(TenantId, ProgramId, CommitmentId, Revision, CommandId, IntentSha256, ActorId, OccurredAt);
