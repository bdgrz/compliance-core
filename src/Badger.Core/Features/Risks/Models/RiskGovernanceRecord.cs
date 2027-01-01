using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Risks.Models;

/// <summary>
///     The governance of one risk as its own owners left it: the owner and triggers of its governance stream, the
///     treatment assertion lines and the treatment actions composed from their streams. This is a captured read-side
///     view and is never retained as command state.
/// </summary>
public sealed class RiskGovernanceRecord(long revision, RiskOwnerView? owner,
    IReadOnlyList<RiskControlTreatmentView> treatments, IReadOnlyList<RiskReassessmentTriggerView> triggers,
    IReadOnlyList<RiskTreatmentActionView> actions, IReadOnlyDictionary<(Uuid ActionId, Uuid SubmissionId), Uuid> submitters)
{
    /// <summary>An empty record for a risk with no governance facts yet.</summary>
    public static RiskGovernanceRecord Empty { get; } = new(0, null, [], [], [], new Dictionary<(Uuid ActionId, Uuid SubmissionId), Uuid>());

    /// <summary>The revision of the risk's governance stream.</summary>
    public long Revision { get; } = revision;

    /// <summary>The current owner, or null.</summary>
    public RiskOwnerView? Owner { get; } = owner;

    /// <summary>Every control treatment of every line of the risk, in the order proposed.</summary>
    public IReadOnlyList<RiskControlTreatmentView> Treatments { get; } = treatments;

    /// <summary>Every trigger in the order raised.</summary>
    public IReadOnlyList<RiskReassessmentTriggerView> Triggers { get; } = triggers;

    /// <summary>Every action of the risk in the order added.</summary>
    public IReadOnlyList<RiskTreatmentActionView> Actions { get; } = actions;

    /// <summary>The submitting member of every completion submission.</summary>
    public IReadOnlyDictionary<(Uuid ActionId, Uuid SubmissionId), Uuid> Submitters { get; } = submitters;
}
