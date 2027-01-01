using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.AccessControl.Projections;

/// <summary>Complete transient affected-episode and live-transition history at one exact native cut.</summary>
public sealed record TenantManagerGuardHistorySnapshot(IReadOnlyDictionary<Uuid, TenantManagerEpisodeAuthority> Episodes,
    IReadOnlyDictionary<Uuid, PendingTransition> Pending, IReadOnlyList<DomainEvent> Facts)
{
    public TenantManagerEpisodeAuthority? EpisodeOf(Uuid episode) => Episodes.GetValueOrDefault(episode);
}
