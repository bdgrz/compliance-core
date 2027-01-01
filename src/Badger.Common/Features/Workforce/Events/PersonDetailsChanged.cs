using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.Models;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Events;

/// <summary>Named changed details, with actual values in the existing verified native person content.</summary>
[Discriminator("bdgrz.workforce.person.details.changed", 1)]
public sealed record PersonDetailsChanged(PersonHeader Header, ImmutableContentRef Content, ImmutableContentRef Change,
    bool Changed, OperationProvenance Operation, ImmutableContentRef FirstResponse, ImmutableContentRef OperationResult,
    PersonDetailChanges ChangedFields) : DomainEvent, IPersonNativeFact;
