using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
namespace Badger.Features.Artifacts.Contracts;

/// <summary>
/// Inspection hook for stored content, such as validation or malware scanning.
/// </summary>
public interface IArtifactInspector
{
    ValueTask<ArtifactInspectionResult> InspectAsync(ArtifactContentReference content,
        CancellationToken ct = default);
}
