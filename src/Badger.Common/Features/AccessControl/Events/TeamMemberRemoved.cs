using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     A member's team assignment ended. The fact is the native acceptance of the logical
///     <paramref name="CommandId" /> on the team-member stream; a retirement removal carries the termination event
///     that proves the closed membership episode.
/// </summary>
[Discriminator("bdgrz.rbac.team-member.removed", 2)]
public sealed record TeamMemberRemoved(Uuid TenantId, Uuid TeamId, Uuid MemberId, Uuid MembershipEpisodeId,
    Uuid AssignmentEventId, Uuid? TerminationEventId, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
