using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>
///     The tenant gave up the slug and the slug is retired for good.
/// </summary>
[Discriminator("bdgrz.tenant-slug.surrendered", 1)]
public sealed record TenantSlugSurrendered(Uuid TenantId, string Slug, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
