using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     A role was renamed. The fact is the native acceptance of the rename.
/// </summary>
[Discriminator("bdgrz.rbac.role.renamed", 1)]
public sealed record RoleRenamed(Uuid TenantId, Uuid RoleId, string Name, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
