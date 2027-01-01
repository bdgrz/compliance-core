using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>
///     The slug is claimed for the tenant. The fact is the native acceptance of the claim on the slug owner.
/// </summary>
[Discriminator("bdgrz.tenant-slug.registered", 1)]
public sealed record TenantSlugRegistered(Uuid TenantId, string Slug, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
