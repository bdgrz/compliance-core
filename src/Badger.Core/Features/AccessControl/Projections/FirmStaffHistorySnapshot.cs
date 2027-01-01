using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Projections;

/// <summary>Verified transient staff decisions; history never lives in the compact owner.</summary>
public sealed class FirmStaffHistorySnapshot(IReadOnlyList<FirmStaffChangeRecorded> changes)
{
    public IReadOnlyList<FirmStaffChangeRecorded> Changes { get; } = changes;

    public bool Matches(FirmStaffChangeRecorded change) => change.Metadata is not null &&
        Changes.Any(actual => actual.Metadata == change.Metadata && actual == change);
}
