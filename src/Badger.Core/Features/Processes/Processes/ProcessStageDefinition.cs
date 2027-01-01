using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.Processes.Processes;

/// <summary>
///     One stage of an ordered process and the receivers it dispatches. <paramref name="PerTarget" /> overrides the
///     stage-name convention of <see cref="IsPerTarget" /> for a stage whose name does not say whether it dispatches
///     once per canonical target.
/// </summary>
public sealed record ProcessStageDefinition(string Stage, IReadOnlyList<string> Receivers, string? Rule = null,
    bool? PerTarget = null)
{
    /// <summary>
    ///     How the stage walks the record's canonical targets. The default follows the stage name, which is how every
    ///     process before the interleaved stage behaves.
    /// </summary>
    public StageTargeting Targeting { get; init; } = StageTargeting.ByStageName;

    /// <summary>Stages that acquire keys dispatch once per canonical target; others dispatch once.</summary>
    public bool IsPerTarget => PerTarget ?? (Targeting switch
    {
        StageTargeting.Once => false,
        StageTargeting.EachReceiver or StageTargeting.Interleaved => true,
        _ => Stage is "acquire" or "reserve" or "claim" or "protect" or "authorize" or "release" or "settle" or "materialize",
    });

    /// <summary>
    ///     True when the canonical targets are the outer loop and the receivers the inner one, so one global key order
    ///     is walked and every target offers itself to every receiver in turn.
    /// </summary>
    public bool IsInterleaved => Targeting == StageTargeting.Interleaved;

    /// <summary>Stages that still run after an abort has fenced the receiving operation.</summary>
    public bool RunsAfterAbort => Stage is "settle" or "release";
}
