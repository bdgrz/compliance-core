using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>
///     A requested slug change ended because the slug owner refused the new slug.
/// </summary>
[Discriminator("bdgrz.tenant-slug.change-rejected", 1)]
public sealed record TenantSlugChangeRejected(Uuid TenantId, string OldSlug, string NewSlug, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
