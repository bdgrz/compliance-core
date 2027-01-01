using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Controls.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Services;

/// <summary>
///     Deterministic team assignment and removal commands dispatched by internal reactors, so replays reuse one
///     logical id. System callers bind to the member's current episode and the owner's current state by sending an
///     empty episode and negative expectations; a caller that registered the member itself passes the episode it
///     registered so a replay can never assign a later episode.
/// </summary>
static class TeamMemberEffects
{
    /// <summary>The assignment command a source event causes for one member on one team.</summary>
    public static AssignTeamMember Assign(Uuid tenantId, Uuid teamId, Uuid memberId,
        Uuid memberEpisodeId = default) =>
        new(tenantId, teamId, memberId, memberEpisodeId, -1, -1);

    /// <summary>
    ///     The removal a source event causes for one proven assignment. The command id names the assignment episode, and
    ///     the command carries the exact membership episode, revision and generation the source facts proved, so the
    ///     removal can close that assignment and never a newer one.
    /// </summary>
    public static RemoveTeamMember Remove(Uuid tenantId, Uuid teamId, TeamAssignmentSource source) =>
        new(tenantId, teamId, source.MemberId, source.MembershipEpisodeId,
            checked((long)source.Revision), checked((long)source.Generation));
}
