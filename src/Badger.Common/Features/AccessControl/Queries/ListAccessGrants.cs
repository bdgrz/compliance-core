using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.access-grant.list", 1)]
public sealed record ListAccessGrants(Uuid TenantId)
    : IRequest<AccessGrantSetView>, IRbacManagementRequest, ICallable;
