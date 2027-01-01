using System.Globalization;
using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.MethodologyTemplates.Commands;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Removes a member from a team. The addressed relationship and observed assignment revision provide its logical
///     identity, so an exact retry replays the original acceptance. <paramref name="MemberEpisodeId" /> is the member episode whose
///     assignment is removed; <paramref name="ExpectedAssignmentRevision" /> and
///     <paramref name="ExpectedAssignmentGeneration" /> are the assignment owner's revision and assignment generation
///     the caller observed. Internal system callers send <see cref="Uuid.Empty" /> for the episode and negative
///     expectations to remove the owner's current assignment.
/// </summary>
[Discriminator("bdgrz.rbac.team-member.remove", 2)]
public sealed record RemoveTeamMember(Uuid TenantId, Uuid TeamId, Uuid MemberId,
    Uuid MemberEpisodeId, long ExpectedAssignmentRevision, long ExpectedAssignmentGeneration)
    : IRequest<AdministratorTransitionResponse>, IClientRbacMutationRequest, ICallable, IIdentifiedRequest
{
    [JsonIgnore]
    public Uuid OperationId => Uuid.CreateVersion5(TeamId, string.Create(CultureInfo.InvariantCulture,
        $"team-member:remove\n{TenantId}\n{MemberId}\n{MemberEpisodeId}\n{ExpectedAssignmentRevision}\n{ExpectedAssignmentGeneration}"));

    Uuid IIdentifiedRequest.RequestId => OperationId;
}
