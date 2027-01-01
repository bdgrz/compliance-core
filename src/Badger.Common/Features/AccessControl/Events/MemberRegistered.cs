using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     A member was registered. The registration's logical <paramref name="CommandId" /> is the membership
///     episode id, and the fact is the native acceptance of that logical operation on the member stream.
/// </summary>
[Discriminator("bdgrz.rbac.member.registered", 1)]
public sealed record MemberRegistered(Uuid TenantId, Uuid MemberId, Uuid UserId, string Affiliation,
    Uuid MembershipEpisodeId, DateOnly? MembershipExpiresOn, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, IReadOnlyList<Uuid>? ProgramIds = null) : DomainEvent, INativeOperationFact;
