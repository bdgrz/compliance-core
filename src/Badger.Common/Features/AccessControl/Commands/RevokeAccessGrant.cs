using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
namespace Badger.Features.AccessControl.Commands;

[Discriminator("bdgrz.access-grant.revoke", 1)]
public sealed record RevokeAccessGrant(Uuid TenantId, Uuid GrantId)
    : IRequest, IClientRbacMutationRequest, ICallable;
