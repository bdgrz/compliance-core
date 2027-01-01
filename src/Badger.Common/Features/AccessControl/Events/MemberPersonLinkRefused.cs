using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Workforce.Models;
using Cntryl.Portia;

namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.rbac.member.person-link.refused", 1)]
public sealed record MemberPersonLinkRefused(Uuid TenantId, Uuid MemberId, Uuid UserId, Uuid PersonId, Uuid LinkId, long ExpectedGeneration, long Generation, string Reason,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
