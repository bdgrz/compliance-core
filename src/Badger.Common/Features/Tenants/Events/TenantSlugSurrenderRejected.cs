using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>
///     The tenant does not own the slug; the fact answers exactly one surrender operation.
/// </summary>
[Discriminator("bdgrz.tenant-slug.surrender-rejected", 1)]
public sealed record TenantSlugSurrenderRejected(Uuid TenantId, string Slug, Uuid CommandId, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
