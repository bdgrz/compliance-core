using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Tenants.Models;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.tenant.member.get", 1)]
public sealed record GetTenantMember(Uuid TenantId, Uuid UserId)
    : IReadOnlyRequest, IRequest<TenantMembershipView>, IRbacManagementRequest, ICallable;
