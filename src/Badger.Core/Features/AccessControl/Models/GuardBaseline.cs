using Badger.Features.AccessControl.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     The compact set of administrator contributions rebuilt from an authoritative source cut while admission to
///     the guard was fenced. The first guard fact of a tenant references it as its source proofs.
/// </summary>
public sealed record GuardBaseline(IReadOnlyList<GuardBaselineContribution> Contributions, DateTimeOffset CapturedAt)
{
    /// <summary>Schema of the frozen baseline content.</summary>
    public const string Schema = "tenant-manager-baseline.v1";
}
