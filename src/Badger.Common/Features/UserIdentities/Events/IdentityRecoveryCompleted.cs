using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Contracts;
namespace Badger.Features.UserIdentities.Events;

/// <summary>The accepted swap finished: the replacement is registered and the old identity revoked to it.</summary>
[Discriminator("bdgrz.identity-recovery.identity-recovery-completed", 1)]
public sealed record IdentityRecoveryCompleted(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation, Uuid ChallengeId,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, IIdentityRecoveryFact;
