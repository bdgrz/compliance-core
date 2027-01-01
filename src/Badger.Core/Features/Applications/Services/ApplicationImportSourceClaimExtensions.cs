using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Applications.Services;

static class ApplicationImportSourceClaimExtensions
{
    /// <summary>The governed observation fields a staged row would change in the published observation.</summary>
    public static IReadOnlyList<string> ChangedFields(this ApplicationImportSourceClaimRecord claim,
        ApplicationImportStagedRow row)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(row);
        var changed = new List<string>();
        if (claim.Observation.Name.Trim() != row.Name?.Trim())
            changed.Add("name");
        if (claim.Observation.Purpose.Trim() != row.Purpose?.Trim())
            changed.Add("purpose");
        if (claim.Observation.OwnerReference?.Trim() != row.OwnerReference?.Trim())
            changed.Add("owner_reference");
        return changed.AsReadOnly();
    }
}
