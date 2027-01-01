using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Events;

/// <summary>The native acceptance of <see cref="ReserveEmail" />, the first reservation of the address.</summary>
[Discriminator("bdgrz.email-address.reserved", 1)]
public sealed record EmailAddressReserved(
    Uuid UserId,
    string EmailAddress,
    OperationProvenance Operation,
    ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
