using Cntryl.Portia;
using Badger.Features.Tenants.Contracts;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

sealed class ActiveTenant : ITenantActivity
{
    public ValueTask<bool> IsActiveAsync(Uuid tenantId, CancellationToken ct = default) =>
        ValueTask.FromResult(true);
}
