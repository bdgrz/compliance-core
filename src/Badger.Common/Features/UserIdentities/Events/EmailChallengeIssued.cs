using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Events;

/// <summary>
///     The native acceptance of <see cref="IssueEmailChallenge" />. It carries the hash of the bearer token, never the
///     token; delivery of the token to the mailbox is a technical effect of the email challenge delivery process and
///     leaves no fact on the address stream.
/// </summary>
[Discriminator("bdgrz.email-address.challenge-issued", 1)]
public sealed record EmailChallengeIssued(
    Uuid UserId,
    string EmailAddress,
    Uuid ChallengeId,
    string TokenHash,
    DateTimeOffset ExpiresAt,
    string TokenKeyId,
    OperationProvenance Operation,
    ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
