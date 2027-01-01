using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Evidence.Models;
namespace Badger.Features.AccessControl.Services;

static class RbacPermissionEffects
{
    public static AssignRolePermission Assign(Uuid tenantId, Uuid roleId, string permission) =>
        new(tenantId, roleId, permission, 0);

    public static RemoveRolePermission Remove(Uuid tenantId, Uuid roleId, RolePermissionView permission)
    {
        if (tenantId == Uuid.Empty || roleId == Uuid.Empty || permission.RoleId != roleId ||
            permission.AssignmentId == Uuid.Empty || permission.Revision == 0 || string.IsNullOrWhiteSpace(permission.Permission))
            throw new InvalidOperationException("Permission cleanup requires the exact owner, assignment episode and source revision.");
        return new RemoveRolePermission(tenantId, roleId, permission.Permission, permission.Revision);
    }
}
