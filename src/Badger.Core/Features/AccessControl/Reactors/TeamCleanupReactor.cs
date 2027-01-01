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
///     Removes a deleted team's members so no orphaned <see cref = "TeamMember"/> assignment survives the team
///     itself. Discovery is source-complete: the live assignments come from the authoritative team-member facts, never
///     from a directory row, so a lagging or empty projector cannot hide a member and the checkpoint cannot advance
///     past an unseen one. Every removal names the exact assignment episode it closes; an assignment that a newer
///     episode replaced is left alone.
/// </summary>
public sealed partial class TeamCleanupReactor(
    IRequestBus bus,
    IDomainEventReader events,
    IAggregateReader reader)
    : IReactor,
      IReactorHandler<TeamDeleted>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<TeamDeleted> context, CancellationToken ct)
    {
        var tenantId = context.Trigger.TenantId;
        var teamId = context.Trigger.TeamId;
        var live = await RbacRelationshipSource.LiveMembersAsync(events, tenantId, teamId, ct).ConfigureAwait(false);
        foreach (var assignment in live)
        {
            var removal = await bus.SendAsync(TeamMemberEffects.Remove(tenantId, teamId, assignment),
                context, ct).ConfigureAwait(false);
            if (removal.IsSuccess)
                continue;
            // A removal that lost to a concurrent removal or a newer assignment episode is settled, not failed.
            var owner = await reader.HydrateAsync(new TeamMember(tenantId, teamId, assignment.MemberId), ct)
                .ConfigureAwait(false);
            if (owner.IsAssigned && owner.AssignmentEventId == assignment.AssignmentEventId)
                throw new ReactionCommandFailedException(removal.Error);
        }

        return Result.Success;
    }
}
