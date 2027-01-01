using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests;

/// <summary>Builds well-formed native team assignment facts for tests that only need an assigned member.</summary>
static class TeamMemberFacts
{
    static readonly ActorReference Actor = ActorReference.ForSystemProcess("system", "system");

    /// <summary>The provenance of a team operation on <paramref name="owner" /> under a logical id.</summary>
    public static OperationProvenance Provenance(TeamMember owner, Uuid commandId, string commandKind,
        ActorReference? actor = null, string authoredIntentSha256 = "", string episode = "current") =>
        owner.Provenance(commandId, commandKind, actor ?? Actor, episode, null,
            authoredIntentSha256.Length == 0 ? new string('a', 64) : authoredIntentSha256,
            new DateTimeOffset(2026, 10, 23, 12, 0, 0, TimeSpan.Zero));

    /// <summary>A frozen first response reference.</summary>
    public static ImmutableContentRef FirstResponse() => new(Uuid.CreateVersion4(), new string('b', 64), 2,
        "application/json", "first-response-descriptor.v1");

    /// <summary>Assigns the member for the episode (an empty episode stays empty) without any expectation, under a fresh logical id unless one is given.</summary>
    public static Result Assign(this TeamMember owner, Uuid membershipEpisodeId = default, Uuid commandId = default) =>
        owner.ApplyAssignment(Provenance(owner, commandId == Uuid.Empty ? Uuid.CreateVersion4() : commandId,
            "AssignTeamMember"), membershipEpisodeId == Uuid.Empty ? Uuid.CreateVersion4() : membershipEpisodeId, -1, -1);

    /// <summary>Removes the current assignment without any expectation, under a fresh logical id.</summary>
    public static Result Remove(this TeamMember owner) =>
        owner.ApplyRemoval(Provenance(owner, Uuid.CreateVersion4(), "RemoveTeamMember"), Uuid.Empty, -1, -1);

    public static TeamMemberAssigned Assigned(Uuid tenantId, Uuid teamId, Uuid memberId,
        Uuid membershipEpisodeId = default, Uuid commandId = default)
    {
        var id = commandId == Uuid.Empty ? Uuid.CreateVersion4() : commandId;
        return new TeamMemberAssigned(tenantId, teamId, memberId, membershipEpisodeId, id,
            Provenance(new TeamMember(tenantId, teamId, memberId), id, "AssignTeamMember"), null);
    }

    public static TeamMemberRemoved Removed(Uuid tenantId, Uuid teamId, Uuid memberId, Uuid membershipEpisodeId,
        Uuid assignmentEventId, Uuid? terminationEventId = null, Uuid commandId = default)
    {
        var id = commandId == Uuid.Empty ? Uuid.CreateVersion4() : commandId;
        return new TeamMemberRemoved(tenantId, teamId, memberId, membershipEpisodeId, assignmentEventId,
            terminationEventId, id, Provenance(new TeamMember(tenantId, teamId, memberId), id, "RemoveTeamMember"),
            null);
    }
}
