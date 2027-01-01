using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Readers;
namespace Badger.Features.AccessControl.Reactors;
/// <summary>
///     Removes a deleted role's permission assignments and team assignments so no orphaned
///     <see cref = "RolePermission"/>/<see cref = "TeamRole"/> assignment survives the role itself. Discovery is
///     source-complete: the live relationships come from the authoritative assignment facts, never from a directory
///     row, so a lagging or empty projector cannot hide one and the checkpoint cannot advance past an unseen one.
///     Every removal names the exact assignment episode and revision it closes; an assignment that a newer episode
///     replaced is left alone.
/// </summary>
public sealed partial class RoleCleanupReactor(
    IRequestBus bus,
    IDomainEventReader events,
    IAggregateReader reader)
    : IReactor,
      IReactorHandler<RoleDeleted>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<RoleDeleted> context, CancellationToken ct)
    {
        var tenantId = context.Trigger.TenantId;
        var roleId = context.Trigger.RoleId;
        foreach (var permission in await RbacRelationshipSource.LivePermissionsAsync(events, tenantId, roleId, ct)
                     .ConfigureAwait(false))
        {
            var removal = await bus.SendAsync(RbacPermissionEffects.Remove(tenantId, roleId, permission),
                context, ct).ConfigureAwait(false);
            if (removal.IsSuccess)
                continue;
            var owner = await reader.HydrateAsync(new RolePermission(tenantId, roleId, permission.Permission), ct)
                .ConfigureAwait(false);
            if (owner.AssignmentId == permission.AssignmentId)
                throw new ReactionCommandFailedException(removal.Error);
        }

        foreach (var team in await RbacRelationshipSource.LiveTeamsAsync(events, tenantId, roleId, ct)
                     .ConfigureAwait(false))
        {
            var removal = await bus.SendAsync(RbacTeamRoleEffects.Remove(tenantId, roleId, team),
                context, ct).ConfigureAwait(false);
            if (removal.IsSuccess)
                continue;
            var owner = await reader.HydrateAsync(new TeamRole(tenantId, team.TeamId, roleId, scope: team.Scope), ct)
                .ConfigureAwait(false);
            if (owner.AssignmentId == team.AssignmentId)
                throw new ReactionCommandFailedException(removal.Error);
        }

        return Result.Success;
    }
}
