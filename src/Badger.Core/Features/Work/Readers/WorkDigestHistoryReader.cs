using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.History;
using Badger.Features.Work.Projections;
using Badger.Features.Work.Aggregates;
namespace Badger.Features.Work.Readers;

/// <summary>Explicit complete technical history and exact current/selected authority.</summary>
public sealed class WorkDigestHistoryReader(IAggregateReader reader, IDomainEventReader events, ISourceFactResolver sources)
{
    public async ValueTask<WorkDigestDispatchHistorySnapshot> ReadDispatchAsync(Uuid tenant, Uuid member,
        CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new WorkDigestDispatch(tenant, member), ct).ConfigureAwait(false);
        return await WorkDigestDispatchHistory.ReadAsync(events, owner, ct).ConfigureAwait(false);
    }
    public async ValueTask<WeeklyWorkDigestHistorySnapshot> ReadWeeklyAsync(Uuid tenant, Uuid digest,
        CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new WeeklyWorkDigest(tenant, digest), ct).ConfigureAwait(false);
        return await WeeklyWorkDigestHistory.ReadAsync(events, sources, owner, ct).ConfigureAwait(false);
    }
}
