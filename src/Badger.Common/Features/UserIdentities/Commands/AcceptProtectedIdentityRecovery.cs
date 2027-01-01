using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Events;
namespace Badger.Features.UserIdentities.Commands;

/// <summary>Accepts the swap once both identity slots are protected; an accepted swap completes forward.</summary>
[Discriminator("bdgrz.identity-recovery.accept-protected", 1)]
public sealed record AcceptProtectedIdentityRecovery(Uuid CommandId, SourceFactProof<IdentityRecoveryPrepared> Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid ChallengeId,
    ImmutableContentRef ProtectionProofs)
    : IIdentityRecoveryStepReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
