using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Events;

/// <summary>Native identified person receipt; complete values and mutation proof are immutable content.</summary>
[Discriminator("bdgrz.workforce.person.membership-correlated", 2)]
public sealed record PersonMembershipCorrelationRecorded(PersonHeader Header, ImmutableContentRef Content, ImmutableContentRef Change,
    bool Changed, OperationProvenance Operation, ImmutableContentRef FirstResponse, ImmutableContentRef OperationResult)
    : DomainEvent, IPersonNativeFact;
