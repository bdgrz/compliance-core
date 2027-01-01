using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Artifacts.Models;

/// <summary>
/// The outcome of the storage-level disposition hook.
/// </summary>
public enum ArtifactDeletionResult
{
    Deleted,
    NotFound,
    Held,
}
