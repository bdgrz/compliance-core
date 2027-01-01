using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>
///     A tenant started surrendering its confirmed slug.
/// </summary>
[Discriminator("bdgrz.tenant-slug.surrender-requested", 1)]
public sealed record TenantSlugSurrenderRequested(Uuid TenantId, string Slug, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
