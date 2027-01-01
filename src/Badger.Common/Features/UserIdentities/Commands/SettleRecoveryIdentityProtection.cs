using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.UserIdentities.Commands;

/// <summary>Settles the protection of one identity slot after the recovery completed or its preparation was rejected.</summary>
[Discriminator("bdgrz.identity-recovery.settle-protection", 1)]
public sealed record SettleRecoveryIdentityProtection(Uuid CommandId, SettleRecoveryIdentityProtectionSourceProof Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid ChallengeId,
    Uuid IdentityId)
    : IIdentityRecoveryStepReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
