using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Models;
using Cntryl.Portia;

namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.rbac.member.person-link.admitted", 1)]
public sealed record MemberPersonLinkAdmitted(Uuid TenantId, Uuid MemberId, Uuid UserId, Uuid PersonId, Uuid LinkId, long Generation,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
