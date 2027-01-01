using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Events;
namespace Badger.Features.UserIdentities.Commands;

/// <summary>Registers the replacement identity for the account, or returns the proof of its existing same-account registration.</summary>
[Discriminator("bdgrz.identity-recovery.register-recovered-identity", 1)]
public sealed record RegisterRecoveredIdentity(Uuid CommandId, SourceFactProof<IdentityRecoveryAccepted> Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid ChallengeId,
    Uuid AccountId, Uuid ReplacementIdentityId, ImmutableContentRef ProtectionProofManifest)
    : IIdentityRecoveryStepReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
