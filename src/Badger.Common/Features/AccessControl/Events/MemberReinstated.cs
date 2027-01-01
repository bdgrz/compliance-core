using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.rbac.member.reinstated", 1)]
public sealed record MemberReinstated(Uuid TenantId, Uuid MemberId, Uuid UserId,
    string Affiliation, Uuid ReinstatedByMemberId, string ReinstatedByDisplay,
    DateTimeOffset ReinstatedAt, OperationProvenance Operation, ImmutableContentRef Intent,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
