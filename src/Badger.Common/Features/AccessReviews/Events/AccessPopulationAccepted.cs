using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>A population was attested and frozen as an immutable snapshot of its raw facts.</summary>
[Discriminator("bdgrz.access_population.accepted", 2)]
public sealed record AccessPopulationAccepted(Uuid TenantId, Uuid PopulationId,
    long Revision, Uuid SnapshotId, string ContentSha256, Uuid CalculationId, string Attestation,
    ActorReference AcceptedBy, DateTimeOffset AcceptedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
