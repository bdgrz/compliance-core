using Cntryl.Portia;
namespace Badger.Features.Tenants.Models;

public sealed record TenantProvisioningStatusView(Uuid TenantId, string Status, string? FailureCode);
