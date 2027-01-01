using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     A role was deleted. The fact is the native acceptance of the deletion and the source of role cleanup.
/// </summary>
[Discriminator("bdgrz.rbac.role.deleted", 1)]
public sealed record RoleDeleted(Uuid TenantId, Uuid RoleId, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
