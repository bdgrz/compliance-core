using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Artifacts.Models;

/// <summary>
/// The outcome of inspecting one content reference.
/// </summary>
public sealed record ArtifactInspectionResult(ArtifactInspectionState State);
