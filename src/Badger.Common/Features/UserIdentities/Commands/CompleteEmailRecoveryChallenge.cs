using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Events;
namespace Badger.Features.UserIdentities.Commands;

/// <summary>Completes the original email challenge of a finished recovery without clearing a newer challenge slot.</summary>
[Discriminator("bdgrz.identity-recovery.complete-email-challenge", 1)]
public sealed record CompleteEmailRecoveryChallenge(Uuid CommandId, SourceFactProof<IdentityRecoveryCompleted> Source, EventStreamAddress Target, Uuid OperationId,
    long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid ChallengeId)
    : IIdentityRecoveryStepReceiver
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
