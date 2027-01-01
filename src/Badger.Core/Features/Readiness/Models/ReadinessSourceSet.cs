using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Projections;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Readiness.Models;

/// <summary>
///     The program's canonical source records, with their histories, read once for one readiness
///     run. The rules resolve each record as of the assessment time; readiness never stores a
///     second copy of source state. A family whose scan hit the read limit is listed as truncated.
/// </summary>
public sealed record ReadinessSourceSet(IReadOnlyList<ReadinessBoundaryInput> Boundaries,
    IReadOnlyList<ReadinessCommitmentInput> Commitments, IReadOnlyList<ReadinessRiskInput> Risks,
    IReadOnlyList<SnapshotView> Snapshots)
{
    public static ReadinessSourceSet Empty { get; } = new([], [], [], []);

    public IReadOnlyList<ReadinessAccessReviewScopeInput> AccessReviewScopes { get; init; } = [];

    public IReadOnlyList<ReadinessProviderInput> Providers { get; init; } = [];

    public IReadOnlyList<ReadinessTechnologyInventoryInput> TechnologyInventory { get; init; } = [];

    public ReadinessWorkforceRosterSnapshotInput? WorkforceRosterSnapshot { get; init; }

    public IReadOnlyList<string> TruncatedFamilies { get; init; } = [];
}
