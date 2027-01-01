using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     A draft's complete observed facts were replaced. <paramref name="FactsContent" /> is the complete
///     <see cref="AccessPopulationFacts" /> as verified immutable content, so no list can be truncated by an event
///     size.
/// </summary>
[Discriminator("bdgrz.access_population.facts_recorded", 2)]
public sealed record AccessPopulationFactsRecorded(Uuid TenantId,
    Uuid PopulationId, long Revision, ImmutableContentRef FactsContent, ActorReference RecordedBy,
    DateTimeOffset RecordedAt, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
