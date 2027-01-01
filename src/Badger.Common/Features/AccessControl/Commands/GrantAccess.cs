using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Commands;

[Discriminator("bdgrz.access-grant.issue", 1)]
public sealed record GrantAccess(Uuid TenantId, Uuid GrantId, AccessGrantProposal Proposal)
    : IRequest, IClientRbacMutationRequest, ICallable;
