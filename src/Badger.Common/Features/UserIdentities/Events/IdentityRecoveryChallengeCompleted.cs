using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.UserIdentities.Events;

/// <summary>Completes the original email challenge of a finished recovery; a newer challenge slot is never cleared.</summary>
[Discriminator("bdgrz.identity-recovery.challenge-completed", 1)]
public sealed record IdentityRecoveryChallengeCompleted(
    Uuid UserId,
    string EmailAddress,
    Uuid ChallengeId,
    Uuid OldIdentityId,
    Uuid ReplacementIdentityId,
    DateTimeOffset CompletedAt,
    OperationProvenance Operation,
    ImmutableContentRef Intent,
    ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
