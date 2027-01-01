using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Contracts;
namespace Badger.Features.UserIdentities.Events;

/// <summary>The recovery owner froze the exact both-proof-verified candidate from the claimed challenge. This is a preparation, not an accepted swap.</summary>
[Discriminator("bdgrz.identity-recovery.identity-recovery-prepared", 1)]
public sealed record IdentityRecoveryPrepared(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation, Uuid ChallengeId,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, IIdentityRecoveryFact;
