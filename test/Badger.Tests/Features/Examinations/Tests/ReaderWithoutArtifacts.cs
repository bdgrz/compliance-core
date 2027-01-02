using Cntryl.Portia;
using Badger.Features.Evidence.Aggregates;
namespace Badger.Tests.Features.Examinations.Tests;

/// <summary>Reads as if every evidence artifact had been removed since the first attempt.</summary>
sealed class ReaderWithoutArtifacts(IAggregateReader inner) : IAggregateReader
{
    public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate =>
        aggregate is EvidenceArtifact ? ValueTask.FromResult(aggregate) : inner.HydrateAsync(aggregate, ct);
}
