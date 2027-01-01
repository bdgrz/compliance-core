using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Events;

/// <summary>The native acceptance of <see cref="CompleteEmailChallenge" />; the bearer token never enters the fact.</summary>
[Discriminator("bdgrz.email-address.verified", 1)]
public sealed record EmailAddressVerified(
    Uuid UserId,
    string EmailAddress,
    Uuid ChallengeId,
    OperationProvenance Operation,
    ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
