using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessReviews.Events;

/// <summary>
///     A population draft was opened for one exact system-instance revision. It is the root native fact of the
///     population's opening operation; the logical id of <paramref name="Operation" /> is the population id.
/// </summary>
[Discriminator("bdgrz.access_population.opened", 2)]
public sealed record AccessPopulationOpened(Uuid TenantId, Uuid PopulationId,
    Uuid ApplicationId, Uuid SystemInstanceId, long SystemInstanceRevision,
    DateTimeOffset ObservedAt, string SourceKind, string Source, ActorReference OpenedBy,
    DateTimeOffset OpenedAt, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
