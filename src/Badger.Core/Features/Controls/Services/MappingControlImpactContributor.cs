using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Projections;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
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
using Badger.Features.ControlMappings.Readers;
using Badger.Features.Controls.Models;
namespace Badger.Features.Controls.Services;

/// <summary>
///     Reports the program's active and pending criterion mappings that name the Control. The
///     mapping lines are the authoritative, lag-free source. Approval never remaps them:
///     a mapping to a superseded or retired version must be remapped or retired explicitly.
/// </summary>
public sealed class MappingControlImpactContributor(ControlMappingReader mappings)
    : IControlImpactContributor
{
    public string Context => "mappings";

    public async ValueTask<Result<ControlImpactContribution>> ContributeAsync(
        ControlReadSnapshot subject, IReadOnlyList<ControlChange> changes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var snapshot = await mappings.ReadProgramAsync(subject.TenantId, subject.ProgramId, ct)
            .ConfigureAwait(false);
        var retirement = !subject.HasOpenDraft;
        var records = snapshot.Mappings
            .Where(mapping => mapping.ControlId == subject.Id &&
                mapping.Status is "active" or "pending")
            .Select(mapping => new ControlAffectedRecord(subject.TenantId, Context,
                "control_criterion_mapping", mapping.MappingId,
                mapping.ActiveControlVersionId ?? mapping.Versions[^1].ControlVersionId,
                (mapping.Status == "pending"
                    ? "A pending mapping proposal for " + mapping.CriterionIdentifier
                    : "The accepted mapping to " + mapping.CriterionIdentifier) +
                (retirement
                    ? " names this Control; retire it or map the criterion to another control."
                    : " names this Control; remap it to the successor version after approval.")))
            .ToArray();
        return ControlImpactRecords.Contribution(Context, records);
    }
}
