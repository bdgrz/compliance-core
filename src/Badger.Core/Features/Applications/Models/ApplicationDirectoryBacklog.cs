using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Applications.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Applications.Models;

/// <summary>
/// Inspects tenant events after the ApplicationDirectoryV2 checkpoint. The scan stops at
/// <see cref="ScanLimit"/> so a lagging worker costs one bounded read, never tenant history.
/// </summary>
public static class ApplicationDirectoryBacklog
{
    public const int ScanLimit = 256;

    public static async ValueTask<ApplicationDirectoryBacklogScan> FindAsync(
        IApplicationDirectoryReader directory, IDomainEventReader events, Uuid tenantId,
        Func<DomainEvent, bool> match, CancellationToken ct)
    {
        var checkpoint = await directory.LoadCheckpointAsync(tenantId, ct).ConfigureAwait(false);
        var scanned = 0;
        await foreach (var pending in events.ReadAsync(EventStreamPattern.ForPattern(
                           tenantId.ToString()), checkpoint.Cursor, ct).ConfigureAwait(false))
        {
            // Exceeded means a record exists beyond the limit, not that the limit was reached.
            if (scanned++ == ScanLimit)
                return new ApplicationDirectoryBacklogScan(null, true);
            if (match(pending.Event))
                return new ApplicationDirectoryBacklogScan(pending.Event, false);
        }
        return default;
    }
}
