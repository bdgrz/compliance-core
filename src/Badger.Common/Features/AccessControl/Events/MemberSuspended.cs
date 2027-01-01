using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.rbac.member.suspended", 1)]
public sealed record MemberSuspended(Uuid TenantId, Uuid MemberId, Uuid UserId,
    Uuid SuspendedByMemberId, string SuspendedByDisplay, DateTimeOffset SuspendedAt,
    string Reason, OperationProvenance Operation, ImmutableContentRef Intent, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
