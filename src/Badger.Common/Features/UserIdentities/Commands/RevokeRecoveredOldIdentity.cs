using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Events;
namespace Badger.Features.UserIdentities.Commands;

/// <summary>Revokes the old identity to the replacement, only with the authoritative proof of the replacement registration.</summary>
[Discriminator("bdgrz.identity-recovery.revoke-recovered-old-identity", 1)]
public sealed record RevokeRecoveredOldIdentity(Uuid CommandId, SourceFactProof<IdentityRecoveryAccepted> Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid ChallengeId,
    Uuid OldIdentityId, Uuid ReplacementIdentityId, SourceFactProof<UserIdentityRegistered> ReplacementRegistrationProof)
    : IIdentityRecoveryStepReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
