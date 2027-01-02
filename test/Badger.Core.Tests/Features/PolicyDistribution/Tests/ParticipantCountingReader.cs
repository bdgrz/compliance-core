using Badger.Features.PolicyDistribution.Aggregates;
using Cntryl.Portia;

namespace Badger.Tests.Features.PolicyDistribution.Tests;

/// <summary>Counts how many campaign participants a reader had to hydrate.</summary>
sealed class ParticipantCountingReader(IAggregateReader inner) : IAggregateReader
{
    public int Participants { get; private set; }

    public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        if (aggregate is PolicyCampaignParticipant)
            Participants++;
        return inner.HydrateAsync(aggregate, ct);
    }
}
