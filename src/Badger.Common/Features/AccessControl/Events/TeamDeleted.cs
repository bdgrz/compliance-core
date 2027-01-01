using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     A team was deleted. The fact is the native acceptance of the deletion and the source of team cleanup.
/// </summary>
[Discriminator("bdgrz.rbac.team.deleted", 1)]
public sealed record TeamDeleted(Uuid TenantId, Uuid TeamId, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
