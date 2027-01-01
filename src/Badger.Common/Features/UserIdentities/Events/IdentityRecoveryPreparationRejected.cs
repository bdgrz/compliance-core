using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Contracts;
namespace Badger.Features.UserIdentities.Events;

/// <summary>A definite competing association rejected the preparation before acceptance. It fences delayed protection and acceptance.</summary>
[Discriminator("bdgrz.identity-recovery.identity-recovery-preparation-rejected", 1)]
public sealed record IdentityRecoveryPreparationRejected(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation, Uuid ChallengeId,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, IIdentityRecoveryFact;
