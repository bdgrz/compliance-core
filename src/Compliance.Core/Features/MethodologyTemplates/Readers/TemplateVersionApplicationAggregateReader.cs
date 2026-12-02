using Bdgrz.Compliance.Features.MethodologyTemplates.Aggregates;
using Bdgrz.Compliance.Features.MethodologyTemplates.History;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Features.MethodologyTemplates.Readers;

/// <summary>Verifies a version application's captured history before exposing its state.</summary>
sealed class TemplateVersionApplicationAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        var owner = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (owner is TemplateVersionApplication version)
            _ = await TemplateVersionApplicationHistory.ReadAsync(events, version, ct).ConfigureAwait(false);
        return owner;
    }
}
