using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.MethodologyTemplates.Events;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Defines a role within a tenant. <paramref name="RoleId" /> is the immutable creation identity: an exact
///     retry replays the original acceptance and the same identity with a different name conflicts.
/// </summary>
[Discriminator("bdgrz.rbac.role.define", 1)]
public sealed record DefineRole(Uuid TenantId, Uuid RoleId, string Name)
    : IRequest, IClientRbacMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => RoleId;
}
