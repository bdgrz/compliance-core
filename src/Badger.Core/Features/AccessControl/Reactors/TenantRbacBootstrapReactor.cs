using Badger.Features.Kernel.Services;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Events;
namespace Badger.Features.AccessControl.Reactors;

public sealed partial class TenantRbacBootstrapReactor(
    IRequestBus bus)
    : IReactor,
      IReactorHandler<TenantRegistered>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<TenantRegistered> context, CancellationToken ct)
    {
        var tenantId = context.Trigger.TenantId;
        var sourceEventId = context.Trigger.Metadata.EventId;
        var adminRoleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        var ownerBecomesAdministrator = context.Trigger.CreatorIsAdministrator ||
                                        context.Trigger.FirstAdministratorEmail is null;
        List<object> commands =
        [
            new DefineRole(tenantId, adminRoleId, BuiltInRbac.TenantAdministrationRoleName),
            new DefineTeam(tenantId, BuiltInRbac.AdministratorsTeamId(tenantId), BuiltInRbac.AdministratorsTeamName),
        ];
        // Let membership projection start as soon as the admin team exists. The admin role link
        // and core grants stay ahead of the assignment event that triggers tenant activation.
        if (ownerBecomesAdministrator)
        {
            var registration = MemberRegistrationEffects.Register(sourceEventId, tenantId, context.Trigger.OwnerUserId);
            commands.Add(registration);
        }

        commands.Add(RbacTeamRoleEffects.Assign(tenantId, BuiltInRbac.AdministratorsTeamId(tenantId), adminRoleId));
        commands.Add(RbacPermissionEffects.Assign(tenantId, adminRoleId, RbacPermissions.TenantAccess));
        commands.Add(RbacPermissionEffects.Assign(tenantId, adminRoleId, RbacPermissions.TenantRbacManage));
        commands.Add(RbacPermissionEffects.Assign(tenantId, adminRoleId, RbacPermissions.ProgramManage));

        if (ownerBecomesAdministrator)
        {
            var memberId = RbacIds.Member(tenantId, context.Trigger.OwnerUserId);
            commands.Add(TeamMemberEffects.Assign(tenantId, BuiltInRbac.AdministratorsTeamId(tenantId), memberId,
                MemberRegistrationEffects.CommandId(sourceEventId, tenantId, context.Trigger.OwnerUserId)));
            commands.Add(new DesignatePrimaryOrgAdmin(
                EffectIdentity.CommandId(sourceEventId, "primary:creator", tenantId.ToString(), null), tenantId,
                context.Trigger.OwnerUserId,
                MemberRegistrationEffects.CommandId(sourceEventId, tenantId, context.Trigger.OwnerUserId)));
        }

        commands.AddRange(
        [
            new DefineRole(tenantId, BuiltInRbac.ComplianceManagementRoleId(tenantId), BuiltInRbac.ComplianceManagementRoleName),
            new DefineRole(tenantId, BuiltInRbac.ComplianceParticipationRoleId(tenantId), BuiltInRbac.ComplianceParticipationRoleName),
            new DefineRole(tenantId, BuiltInRbac.ViewerRoleId(tenantId), BuiltInRbac.ViewerRoleName),
            new DefineTeam(tenantId, BuiltInRbac.PowerUsersTeamId(tenantId), BuiltInRbac.PowerUsersTeamName),
            new DefineTeam(tenantId, BuiltInRbac.StandardUsersTeamId(tenantId), BuiltInRbac.StandardUsersTeamName),
            new DefineTeam(tenantId, BuiltInRbac.ViewersTeamId(tenantId), BuiltInRbac.ViewersTeamName),
            RbacTeamRoleEffects.Assign(tenantId, BuiltInRbac.PowerUsersTeamId(tenantId), BuiltInRbac.ComplianceManagementRoleId(tenantId)),
            RbacTeamRoleEffects.Assign(tenantId, BuiltInRbac.StandardUsersTeamId(tenantId), BuiltInRbac.ComplianceParticipationRoleId(tenantId)),
            RbacTeamRoleEffects.Assign(tenantId, BuiltInRbac.ViewersTeamId(tenantId), BuiltInRbac.ViewerRoleId(tenantId)),
        ]);
        commands.AddRange(BuiltInRolePermissions.Create(tenantId)
            .Where(grant => grant.RoleId != adminRoleId || grant.Permission is not
                (RbacPermissions.TenantAccess or RbacPermissions.TenantRbacManage or RbacPermissions.ProgramManage)));

        foreach (var command in commands)
        {
            if (command is AssignTeamMember assignment)
            {
                var assigned = await bus.SendAsync(assignment, context, ct).ConfigureAwait(false);
                if (!assigned.IsSuccess)
                    return Result.Failure(assigned.Error);
            }
            else if (command is DefineRole or DefineTeam)
            {
                // A replayed bootstrap meets built-ins that are already defined. A definition the owner refuses
                // as conflicting content (a catalog name migrated by RenameRole since) must not block the
                // checkpoint: the accepted definition stays authoritative. A lost append race is a transient
                // conflict that defined nothing, so it must be retried.
                var defined = await bus.SendAsync((IRequest)command, context, ct).ConfigureAwait(false);
                if (!defined.IsSuccess &&
                    (defined.Error.Kind != RequestErrorKind.Conflict || defined.Error.IsTransient))
                    return Result.Failure(defined.Error);
            }
            else
            {
                var reactionOutcome1 = await bus.SendAsync((IRequest)command, context, ct);
                if (!reactionOutcome1.IsSuccess)
                    return reactionOutcome1;
            }
        }

        return Result.Success;
    }
}
