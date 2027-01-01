using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Projections;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Controls.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Controls.Services;

/// <summary>
///     Reports proposed and accepted risk treatment assertions that name the Control. The
///     risk governance owners are the authoritative, lag-free source. An assertion names
///     an exact control version, so approval never silently carries it to a successor.
/// </summary>
public sealed class RiskTreatmentControlImpactContributor(RiskGovernanceReader governance)
    : IControlImpactContributor
{
    public string Context => "risk_treatments";

    public async ValueTask<Result<ControlImpactContribution>> ContributeAsync(
        ControlReadSnapshot subject, IReadOnlyList<ControlChange> changes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var ledger = await governance.ReadAsync(subject.TenantId, subject.ProgramId, ct).ConfigureAwait(false);
        var retirement = !subject.HasOpenDraft;
        var records = ledger.TreatmentsForControl(subject.Id)
            .Select(treatment => new ControlAffectedRecord(subject.TenantId, Context,
                "risk_control_treatment", treatment.TreatmentId, treatment.ControlVersionId,
                (treatment.Status == "accepted"
                    ? "An accepted treatment of risk " + treatment.RiskId
                    : "A proposed treatment of risk " + treatment.RiskId) +
                (retirement
                    ? " relies on this Control; retiring it removes the treatment basis for the residual assessment."
                    : " names this Control version; assert and review the successor version to keep it.")))
            .ToArray();
        return ControlImpactRecords.Contribution(Context, records);
    }
}
