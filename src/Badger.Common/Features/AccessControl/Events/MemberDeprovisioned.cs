using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

[Discriminator("bdgrz.rbac.member.deprovisioned", 2)]
public sealed record MemberDeprovisioned(Uuid TenantId, Uuid MemberId, Uuid UserId,
    Uuid DeprovisionedByMemberId, string DeprovisionedByDisplay, DateTimeOffset DeprovisionedAt,
    string Reason, Uuid MembershipEpisodeId, OperationProvenance Operation, ImmutableContentRef Intent,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
