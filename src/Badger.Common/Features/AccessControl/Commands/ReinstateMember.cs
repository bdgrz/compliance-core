using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.MethodologyTemplates.Commands;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Reinstates a suspended member episode directly on its authoritative member owner. <paramref name="CommandId" /> is the
///     logical identity of the reinstatement and an exact retry replays the original acceptance.
///     <paramref name="MemberEpisodeId" /> is the suspended episode and <paramref name="ExpectedMemberRevision" /> the
///     member revision the caller observed; a negative revision is unconstrained and reserved for system callers.
/// </summary>
[Discriminator("bdgrz.tenant.member.reinstate", 1)]
public sealed record ReinstateMember(Uuid CommandId, Uuid TenantId, Uuid UserId, Uuid MemberEpisodeId,
    long ExpectedMemberRevision)
    : IRequest<AdministratorTransitionResponse>, IClientRbacMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
