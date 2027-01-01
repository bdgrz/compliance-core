using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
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
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Applications.Services;
namespace Badger.Features.Applications.History;

sealed class EventSourcedApplicationInventoryActivity(IAggregateReader reader,
    IApplicationDirectoryReader directory, LegacySystemInstanceSource legacy)
    : IApplicationInventoryActivity
{
    public async ValueTask<bool> IsDeclaredAsync(Uuid tenantId, Uuid applicationId,
        CancellationToken ct = default)
    {
        var application = await reader.HydrateApplicationAsync(tenantId, applicationId, ct).ConfigureAwait(false);
        return application.IsCreated;
    }

    public async ValueTask<SystemInstanceReferenceState> GetInstanceStateAsync(Uuid tenantId,
        Uuid instanceId, CancellationToken ct = default)
    {
        var source = await reader.HydrateAsync(new DeclaredSystemInstance(tenantId,
            instanceId), ct).ConfigureAwait(false);
        var instance = await directory.GetInstanceAsync(tenantId, instanceId, ct)
            .ConfigureAwait(false);
        if (instance is not null && (instance.TenantId != tenantId ||
                                     instance.SystemInstanceId != instanceId))
            return SystemInstanceReferenceState.Missing;
        if (source.IsCreated)
        {
            // Reference commands wait for the tenant-scoped instance projection, so a
            // just-committed source is a recoverable conflict until visible.
            if (instance is null || instance.Revision < source.Revision)
                return SystemInstanceReferenceState.Pending;
            return instance.ApplicationId == source.ApplicationId
                ? SystemInstanceReferenceState.Declared
                : SystemInstanceReferenceState.Missing;
        }
        if (instance is null)
            return (await legacy.FindPendingAsync(tenantId, instanceId, ct)
                    .ConfigureAwait(false)).Clear
                ? SystemInstanceReferenceState.Missing
                : SystemInstanceReferenceState.Pending;
        // Historical declarations live in application streams; a projected legacy row is
        // authoritative, so no stream is rebuilt for the common case.
        return await legacy.ExistsAsync(tenantId, instance.ApplicationId, instanceId, ct)
            .ConfigureAwait(false)
            ? SystemInstanceReferenceState.Declared
            : SystemInstanceReferenceState.Missing;
    }
}
