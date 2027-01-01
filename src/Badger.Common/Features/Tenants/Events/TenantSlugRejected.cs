using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>
///     The slug owner refused the tenant's first slug.
/// </summary>
[Discriminator("bdgrz.tenant-slug.rejected", 1)]
public sealed record TenantSlugRejected(Uuid TenantId, string Slug, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
