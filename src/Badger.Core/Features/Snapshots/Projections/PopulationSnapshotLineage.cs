using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Snapshots.Aggregates;
namespace Badger.Features.Snapshots.Projections;

/// <summary>Verifies a population snapshot's retained amendment chain within a link budget.</summary>
static class PopulationSnapshotLineage
{
    public static async ValueTask<bool> IsBoundedAsync(IAggregateReader reader, Uuid tenantId,
        PopulationSnapshot leaf, int maximumLinks, CancellationToken ct)
    {
        var seen = new HashSet<Uuid> { leaf.Id };
        var current = leaf;
        for (var links = 0; current.AmendsSnapshotId is { } predecessorId; links++)
        {
            if (links >= maximumLinks || !seen.Add(predecessorId))
                return false;
            var predecessor = await reader.HydrateAsync(
                new PopulationSnapshot(tenantId, predecessorId), ct).ConfigureAwait(false);
            if (!predecessor.IsFrozen || predecessor.Kind != leaf.Kind ||
                predecessor.RootSnapshotId != leaf.RootSnapshotId)
                return false;
            current = predecessor;
        }
        return current.Id == leaf.RootSnapshotId;
    }
}
