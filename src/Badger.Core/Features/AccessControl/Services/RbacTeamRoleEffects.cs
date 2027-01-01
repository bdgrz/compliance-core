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

static class RbacTeamRoleEffects
{
    public static AssignTeamRole Assign(Uuid tenantId, Uuid teamId, Uuid roleId) =>
        new(tenantId, teamId, roleId, 0);

    public static RemoveTeamRole Remove(Uuid tenantId, Uuid roleId, RoleTeamView team)
    {
        if (tenantId == Uuid.Empty || roleId == Uuid.Empty || team.RoleId != roleId ||
            team.TeamId == Uuid.Empty || team.AssignmentId == Uuid.Empty || team.Revision == 0)
            throw new InvalidOperationException("Team role cleanup requires the exact owner, assignment episode and source revision.");
        return new RemoveTeamRole(tenantId, team.TeamId, roleId, team.Revision, team.Scope);
    }
}
