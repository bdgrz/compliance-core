using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Models;
using Cntryl.Portia;

namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.rbac.member.person-link.released", 1)]
public sealed record MemberPersonLinkReleased(Uuid TenantId, Uuid MemberId, Uuid UserId, Uuid PersonId, PersonMemberLink Link, long Generation, NativeFactReference Source,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
