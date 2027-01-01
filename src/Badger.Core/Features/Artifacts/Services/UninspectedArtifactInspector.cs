using Badger.Features.Artifacts.Contracts;
using Badger.Features.Artifacts.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Artifacts.Services;

/// <summary>
/// The default inspector. It never reports content as clean, because no inspection engine is selected.
/// </summary>
public sealed class UninspectedArtifactInspector : IArtifactInspector
{
    public ValueTask<ArtifactInspectionResult> InspectAsync(ArtifactContentReference content,
        CancellationToken ct = default) =>
        ValueTask.FromResult(new ArtifactInspectionResult(ArtifactInspectionState.NotInspected));
}
