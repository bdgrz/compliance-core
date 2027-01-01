using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Models;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Applications.Models;

/// <summary>
/// Finds one historical declaration without retaining every instance in the application
/// aggregate. A projected legacy row is authoritative; the parent stream is read only when the
/// V2 projection may still be missing that declaration.
/// </summary>
public sealed class LegacySystemInstanceSource(IApplicationDirectoryReader directory,
    IDomainEventReader events)
{
    public async ValueTask<bool> ExistsAsync(Uuid tenantId, Uuid applicationId,
        Uuid instanceId, CancellationToken ct)
    {
        var projected = await directory.GetInstanceAsync(tenantId, instanceId, ct)
            .ConfigureAwait(false);
        // The projector never replaces a winning row, so a projected ID is final.
        if (projected is not null)
            return projected.LegacyApplicationRevision is not null &&
                   projected.ApplicationId == applicationId;
        var pending = await FindPendingAsync(tenantId, instanceId, ct).ConfigureAwait(false);
        if (pending.Match is SystemInstanceDeclared match)
            return match.ApplicationId == applicationId;
        if (pending.Clear)
            return false;
        return await ReadDeclarationAsync(events, tenantId, applicationId, instanceId, ct)
            .ConfigureAwait(false) is not null;
    }

    /// <summary>
    /// Reads a legacy declaration from its authoritative application stream. Write paths use
    /// this so a decision never depends on projection progress.
    /// </summary>
    public static async ValueTask<SystemInstanceDeclared?> ReadDeclarationAsync(
        IDomainEventReader events, Uuid tenantId, Uuid applicationId, Uuid instanceId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(events);
        var address = new EventStreamAddress(tenantId.ToString(), "applications",
            applicationId.ToString());
        await foreach (var record in events.ReadAsync(address, 0, ct).ConfigureAwait(false))
        {
            if (record.Event is SystemInstanceDeclared ev &&
                ev.TenantId == tenantId && ev.ApplicationId == applicationId &&
                ev.SystemInstanceId == instanceId)
                return ev;
        }
        return null;
    }

    /// <summary>Scans the bounded V2 backlog for an unprojected legacy declaration.</summary>
    public ValueTask<ApplicationDirectoryBacklogScan> FindPendingAsync(Uuid tenantId,
        Uuid instanceId, CancellationToken ct) =>
        ApplicationDirectoryBacklog.FindAsync(directory, events, tenantId,
            ev => ev is SystemInstanceDeclared declared && declared.SystemInstanceId == instanceId,
            ct);
}
