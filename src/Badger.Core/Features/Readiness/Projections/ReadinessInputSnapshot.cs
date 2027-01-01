using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Readiness.Projections;

/// <summary>
///     The complete typed inputs of one readiness evaluation, frozen once when the run is admitted. Each large part is
///     verified immutable content, so the computation, a replay and a rerun read exactly these inputs and no live
///     source. <paramref name="SourceCuts" /> lists the authoritative read cuts the source scan captured.
/// </summary>
public sealed record ReadinessInputSnapshot(Uuid ProgramId, DateTimeOffset AsOf, Uuid? EditionId,
    ImmutableContentRef? CatalogEdition, ImmutableContentRef Criteria, ImmutableContentRef Mappings,
    ImmutableContentRef EffectiveControls, ImmutableContentRef Sources, ImmutableSelectionManifest SourceCuts)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "readiness-input-snapshot.v1";
}
