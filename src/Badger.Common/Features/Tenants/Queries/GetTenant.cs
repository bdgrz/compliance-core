using Cntryl.Portia;
using Badger.Features.Tenants.Models;
namespace Badger.Features.Tenants.Queries;

[Discriminator("bdgrz.tenant.get", 1)]
public sealed record GetTenant(Uuid TenantId) : IReadOnlyRequest, IRequest<TenantView>, ICallable;
