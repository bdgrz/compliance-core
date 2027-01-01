using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>
///     A tenant asked to change its slug. The fact is the native acceptance of the logical change on the tenant stream.
/// </summary>
[Discriminator("bdgrz.tenant-slug.change-requested", 1)]
public sealed record TenantSlugChangeRequested(Uuid TenantId, string OldSlug, string NewSlug, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact
{
    /// <summary>The caller who asked for the change, when known.</summary>
    public ActorReference? RequestedBy { get; init; }

    /// <summary>When the caller asked for the change, when known.</summary>
    public DateTimeOffset? RequestedAt { get; init; }
}
