using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
namespace Badger.Features.AccessControl.Services;

/// <summary>Applies field-class read permissions before a handler returns, lists, searches, or exports a record.</summary>
public static class FieldRestrictions
{
    public static async ValueTask<FieldRedactor> ForActorAsync(IPermissionAuthorizer permissions,
        Uuid tenantId, Uuid userId, FieldClass fieldClass, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        ArgumentNullException.ThrowIfNull(fieldClass);
        var canRead = await permissions.IsAllowedAsync(tenantId, userId,
                RbacIds.Member(tenantId, userId), fieldClass.ReadPermission, ct)
            .ConfigureAwait(false);
        return new FieldRedactor(fieldClass, canRead);
    }
}
