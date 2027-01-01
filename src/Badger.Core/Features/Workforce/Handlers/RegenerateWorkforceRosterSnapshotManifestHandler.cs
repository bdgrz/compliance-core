using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Snapshots.Projections;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Workforce.Projections;
using Badger.Features.Snapshots.Models;
using Badger.Features.Workforce.Commands;
namespace Badger.Features.Workforce.Handlers;

/// <summary>Regenerates a frozen roster's package manifest from its retained, verified rows.</summary>
public sealed class RegenerateWorkforceRosterSnapshotManifestHandler(IAggregateReader reader)
    : IRequestHandler<RegenerateWorkforceRosterSnapshotManifest,
        PopulationSnapshotManifestRegeneration>
{
    public ValueTask<Result<PopulationSnapshotManifestRegeneration>> HandleAsync(
        IRequestContext<RegenerateWorkforceRosterSnapshotManifest> context,
        CancellationToken ct) =>
        PopulationSnapshotManifest.RegenerateAsync(reader, context.Request.TenantId,
            context.Request.SnapshotId, WorkforceRosterSnapshotContent.Kind, ct);
}
