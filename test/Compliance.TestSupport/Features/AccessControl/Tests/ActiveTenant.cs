using Cntryl.Portia;
using Bdgrz.Compliance.Features.Tenants.Contracts;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Tests.Features.AccessControl.Tests;

sealed class ActiveTenant : ITenantActivity
{
    public ValueTask<bool> IsActiveAsync(Uuid tenantId, CancellationToken ct = default) =>
        ValueTask.FromResult(true);
}
