using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Applications.Aggregates;
namespace Badger.Features.Applications.Services;

/// <summary>Resolves a scope subject from its instance stream, then its legacy application stream.</summary>
public static class ScopedSystemInstanceSource
{
    public static async ValueTask<ScopedSystemInstance?> FindAsync(IAggregateReader reader,
        IDomainEventReader events, Uuid tenantId, Uuid applicationId, Uuid instanceId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var instance = await reader.HydrateAsync(new DeclaredSystemInstance(tenantId,
            instanceId), ct).ConfigureAwait(false);
        if (instance.IsCreated)
            return instance.ApplicationId == applicationId
                ? ScopedSystemInstance.From(instance)
                : null;
        var legacy = await LegacySystemInstanceSource.ReadDeclarationAsync(events, tenantId,
            applicationId, instanceId, ct).ConfigureAwait(false);
        return legacy is null ? null : ScopedSystemInstance.FromLegacy(legacy);
    }
}
