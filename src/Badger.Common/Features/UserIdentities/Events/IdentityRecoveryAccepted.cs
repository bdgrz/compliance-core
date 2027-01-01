using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Contracts;
namespace Badger.Features.UserIdentities.Events;

/// <summary>The recovery owner accepted the swap after both identity slots were protected. An accepted swap completes forward and can no longer be rejected.</summary>
[Discriminator("bdgrz.identity-recovery.identity-recovery-accepted", 1)]
public sealed record IdentityRecoveryAccepted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation, Uuid ChallengeId,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, IIdentityRecoveryFact;
