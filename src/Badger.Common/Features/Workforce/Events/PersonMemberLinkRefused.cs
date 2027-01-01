using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.Models;
using Cntryl.Portia;

namespace Badger.Features.Workforce.Events;

[Discriminator("bdgrz.workforce.person.member-link-refused", 1)]
public sealed record PersonMemberLinkRefused(PersonHeader Header, ImmutableContentRef Content, ImmutableContentRef Change,
    bool Changed, OperationProvenance Operation, ImmutableContentRef FirstResponse, ImmutableContentRef OperationResult,
    PersonMemberLink Link, string Reason) : DomainEvent, IPersonNativeFact;
