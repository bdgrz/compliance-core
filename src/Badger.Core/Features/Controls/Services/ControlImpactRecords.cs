using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Controls.Models;
namespace Badger.Features.Controls.Services;

/// <summary>Bounds one owning context's affected records for a Control impact preview.</summary>
static class ControlImpactRecords
{
    public const int Maximum = 200;

    /// <summary>
    ///     A complete contribution, or a pending one when the context names more records than a
    ///     preview may carry; a pending context blocks the decision rather than hiding records.
    /// </summary>
    public static Result<ControlImpactContribution> Contribution(string context,
        IReadOnlyCollection<ControlAffectedRecord> records) =>
        Result<ControlImpactContribution>.Success(records.Count <= Maximum
            ? new ControlImpactContribution(context, "complete", "authoritative_source",
                [.. records], true)
            : new ControlImpactContribution(context, "pending", "bounded_preview_exceeded",
                [.. records.Take(Maximum)], false));
}
