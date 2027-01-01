using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Operations.Readers;

/// <summary>Finalizes calendar raw transition validation for direct reads and executor-internal hydration alike.</summary>
public sealed class TypeIICalendarAggregateReader(IAggregateReader inner, IDomainEventReader events) : IAggregateReader
{
    /// <inheritdoc />
    public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
        where TAggregate : Aggregate
    {
        var hydrated = await inner.HydrateAsync(aggregate, ct).ConfigureAwait(false);
        if (hydrated is TypeIIObservationCalendar calendar)
            _ = await TypeIICalendarNativeHistory.ReadAsync(calendar, events, ct).ConfigureAwait(false);
        return hydrated;
    }
}
