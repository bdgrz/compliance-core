using Cntryl.Portia;
using Badger.Features.Tenants.Models;
namespace Badger.Features.Tenants.Queries;

[Discriminator("bdgrz.tenant.provisioning_status.get", 1)]
public sealed record GetTenantProvisioningStatus(Uuid TenantId) : IReadOnlyRequest, IRequest<TenantProvisioningStatusView>, ICallable;
