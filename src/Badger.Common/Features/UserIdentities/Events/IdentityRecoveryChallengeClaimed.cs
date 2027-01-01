using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Events;

/// <summary>
///     Consumes an email proof challenge for one old and one replacement identity and freezes the exact candidate.
///     It is the native acceptance of CompleteIdentityRecovery; the proofs are retained as non-bearer provenance.
/// </summary>
[Discriminator("bdgrz.identity-recovery.challenge-claimed", 1)]
public sealed record IdentityRecoveryChallengeClaimed(
    Uuid UserId,
    string EmailAddress,
    Uuid ChallengeId,
    Uuid OldIdentityId,
    Uuid ReplacementIdentityId,
    OperationProvenance Operation,
    ActorReference OriginalActor,
    ImmutableContentRef VerifiedEmailProof,
    ImmutableContentRef VerifiedReplacementProof,
    DateTimeOffset AcceptedAt,
    ImmutableContentRef Intent,
    ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
