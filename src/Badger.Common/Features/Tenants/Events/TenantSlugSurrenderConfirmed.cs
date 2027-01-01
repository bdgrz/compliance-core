using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>
///     The slug owner released the slug the tenant was surrendering.
/// </summary>
[Discriminator("bdgrz.tenant-slug-surrender.confirmed", 1)]
public sealed record TenantSlugSurrenderConfirmed(Uuid TenantId, string Slug, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
