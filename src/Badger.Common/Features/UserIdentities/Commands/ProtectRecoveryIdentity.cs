using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Commands;

/// <summary>Protects one identity slot of a prepared recovery so no competing association can take it before the swap is accepted.</summary>
[Discriminator("bdgrz.identity-recovery.protect-recovery-identity", 1)]
public sealed record ProtectRecoveryIdentity(Uuid CommandId, SourceFactProof<IdentityRecoveryPrepared> Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid ChallengeId,
    Uuid AccountId, Uuid OldIdentityId, Uuid ReplacementIdentityId, Uuid IdentityId, RecoveryIdentityRole IdentityRole)
    : IIdentityRecoveryStepReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
